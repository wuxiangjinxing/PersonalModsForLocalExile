using System.Buffers.Binary;
using System.Text;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;
using static Game;

// Remote Stash: lets the LECE client half open the personal stash panel from any area with a button on the
// character's inventory toolbar. The stash is the stock account stash; this mod only sends the same
// server→client packets that clicking a physical Stash object would, without the walk-up requirement.
// The client reports the real stash panel state (ScreenChanged / GamePanel.Stash) so our server state never
// drifts from the client's own open/close actions (Escape, walking out of range, clicking a physical stash).
public sealed class RemoteStashMod : IMod
{
    const string Channel = "remote-stash";
    const byte Ruleset = 0xA0;
    const string OpenType = "OpenStashRequest";
    const string CloseType = "CloseStashRequest";
    const string ToggleType = "ToggleStashRequest";
    const string OpenedReport = "StashOpenedReport";
    const string ClosedReport = "StashClosedReport";

    public void Load(IModContext mod)
    {
        GameEvents.RulesetAction(Ruleset).Add(mod.Manifest.Id, Handle);
        GameEvents.Command(mod.Manifest.Id, "stash", "/stash [open|close|toggle] — open your stash from anywhere",
            Command);
    }

    static async Task<bool> Handle(Player player, ReadOnlyMemory<byte> payload)
    {
        if (player.Closed || player.LeavingArea || player.PlayerLife <= 0
            || !Decode(payload.Span, out string channel, out string type)) return false;
        if (channel != Channel) return false;
        if (type == OpenedReport) { ReportOpen(player); return true; }
        if (type == ClosedReport) { player.StashOpen = false; return true; }
        if (type == OpenType) { await Open(player); return true; }
        if (type == CloseType) { await Close(player); return true; }
        if (type == ToggleType) { await Toggle(player); return true; }
        return false;
    }

    static void ReportOpen(Player player)
    {
        bool wasOpen = player.StashOpen;
        player.StashOpen = true;
        player.GuildStashOpen = false;
        player.TradeStashOpen = false;
        player.StashOpened = true;
        // Anchor the movement-based close check at the player's current spot so standing still keeps the panel open.
        if (!wasOpen) player.StashAt = player.Walk.Position(AreaTime(player));
    }

    static bool Busy(Player player) =>
        player.TalkingTo != 0 || player.Shop is not null || player.Sale is not null
        || player.BenchOpen || player.ModuleWindow is not null
        || player.GuildStashOpen || player.TradeStashOpen;

    static async Task Open(Player player)
    {
        if (player.StashOpen) return;
        if (Busy(player))
        {
            await player.Commands!.Reply("Close your current window before opening the remote stash.");
            return;
        }
        await RefreshBenchBalance(player, clear: true);
        player.Shop = null;
        player.StashOpen = true;
        player.GuildStashOpen = false;
        player.TradeStashOpen = false;
        player.StashAt = player.Walk.Position(AreaTime(player));

        var stash = PersonalStashOf(player);
        if (!player.StashOpened)
        {
            // First open on this connection: select the account's last tab once, then clear the selection bit
            // so later opens keep the panel's own tab (same sequence as Game.OpenStash).
            player.StashOpened = true;
            player.StashForcedTab = stash.LastTab;
            player.StashForcedUntil = AreaTime(player) + StashForcedWindow;
            await Program.Send(player,
                InstanceWaypoints.OpenUi(InstanceStash.OpenStashUi, player.StashObject, StashSelectAffinity),
                $"remote-stash: 0x007b open personal stash on tab {stash.LastTab} \"{stash.NameOf(stash.LastTab)}\"");
            var tabs = stash.Records(null, SnapshotTabsSent(player, stash), ItemsFor(player));
            await Program.Send(player, InstanceStash.TabList(tabs, stash.StashKind),
                "remote-stash: 0x0136 personal stash tab list without the selection bit");
        }
        else
        {
            await Program.Send(player,
                InstanceWaypoints.OpenUi(InstanceStash.OpenStashUi, player.StashObject, InstanceStash.NoAffinity),
                "remote-stash: 0x007b open personal stash on the panel's own tab");
        }
    }

    static async Task Close(Player player)
    {
        // S→C 0x7b kind 1 toggles the stock stash panel (there is no close-only opcode).
        // The client's StashClosedReport will clear player.StashOpen when the panel actually closes.
        await Program.Send(player,
            InstanceWaypoints.OpenUi(InstanceStash.OpenStashUi, player.StashObject, InstanceStash.NoAffinity),
            "remote-stash: 0x007b toggle personal stash panel");
    }

    static async Task Command(Player player, string[] args)
    {
        string action = args.Length == 0 ? "open" : args[0].ToLowerInvariant();
        if (args.Length > 1 || action is not ("open" or "close" or "toggle"))
        {
            await player.Commands!.Reply("Use /stash [open|close|toggle].");
            return;
        }
        if (action == "toggle") await Toggle(player);
        else if (action == "close") await Close(player);
        else await Open(player);
    }

    static async Task Toggle(Player player)
    {
        if (player.StashOpen) await Close(player);
        else await Open(player);
    }

    // HostRuleset 0xA0 NMOD envelope: magic "NMOD", u16 version, u16 channel length + channel,
    // u16 type length + type, u32 body length + body, i64 sequence.
    static bool Decode(ReadOnlySpan<byte> data, out string channel, out string type)
    {
        channel = type = "";
        if (data.Length < 22 || BinaryPrimitives.ReadUInt32BigEndian(data) != 0x4E4D4F44
            || BinaryPrimitives.ReadUInt16BigEndian(data[4..]) != 1) return false;
        int pos = 6;
        int n = BinaryPrimitives.ReadUInt16BigEndian(data[pos..]); pos += 2;
        if (n is < 1 or > 128 || pos + n + 2 > data.Length) return false;
        channel = Encoding.UTF8.GetString(data.Slice(pos, n)); pos += n;
        n = BinaryPrimitives.ReadUInt16BigEndian(data[pos..]); pos += 2;
        if (n is < 1 or > 128 || pos + n + 4 > data.Length) return false;
        type = Encoding.UTF8.GetString(data.Slice(pos, n)); pos += n;
        uint size = BinaryPrimitives.ReadUInt32BigEndian(data[pos..]); pos += 4;
        return pos + (long)size + 8 == data.Length;
    }
}
