using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using GameServer.Core;
using GameServer.Core.Protocol.Instance;
using GameServer.Core.World;
using static Game;

// LECE's host ruleset (0xA0) carries the panel request, capture toggle and the current champion report.
// The client half (Client/DominationClient.cs) uses the same channel ("domination") and
// message types ("ChampionRequest" / "ChampionToggleRequest" / "ChampionReport") through LocalExile.Client.Sdk.
internal static class ChampionPanel
{
    const string Channel = "domination";
    const byte Ruleset = 0xA0;
    const string RequestType = "ChampionRequest";
    const string ToggleType = "ChampionToggleRequest";
    const string ReportType = "ChampionReport";
    const int MaxLines = 240;
    const int MaxColumns = 76; // ~532 px in Fonts.Small; fits the 624 px label without native wrapping
    static long sequence;
    static Func<Player, bool>? captureEnabled;
    static Func<Player, bool?, bool>? setCapture;

    public static void Register(string owner, Func<Player, bool> getCapture, Func<Player, bool?, bool> toggleCapture)
    {
        captureEnabled = getCapture;
        setCapture = toggleCapture;
        GameEvents.RulesetAction(Ruleset).Add(owner, Handle);
        GameEvents.Command(owner, "champion", "/champion shows your champion's stats (LECE panel: Alt+J)",
            async (player, _) => await ReplySummary(player));
    }

    static async Task<bool> Handle(Player player, ReadOnlyMemory<byte> payload)
    {
        if (player.Closed || player.LeavingArea || !Decode(payload.Span, out var channel, out var type)) return false;
        if (channel != Channel || type is not (RequestType or ToggleType)) return false;
        if (type == ToggleType) setCapture?.Invoke(player, null);
        string json = Report(player);
        if (!player.Closed && !player.LeavingArea)
            await Program.Send(player, InstanceRulesets.Data(Ruleset, Encode(json)), "Domination champion report");
        return true;
    }

    static GolemState.Golem? Champion(Player player) =>
        player.Summons.Fighters.Values.FirstOrDefault(g =>
            player.Summons.Definitions.GetValueOrDefault(g.Id)?.KeepsRaisedLevel == true);

    static async Task ReplySummary(Player player)
    {
        using var scope = ProjectileMutation(player, advance: false);
        var champion = Champion(player);
        if (champion is null)
        {
            await player.Commands!.Reply("You have no active Domination champion.");
            return;
        }
        var m = champion.Monster;
        var affixes = champion.InheritedMods.Affixes.Select(DescribeAffix).Take(6).ToArray();
        await player.Commands!.Reply($"Champion: {m.Variety?.Name ?? "Champion"} (Lv {m.Level}, {m.Rarity}) — "
            + $"生命 {m.Life:N0}/{m.MaxLife:N0}");
        foreach (string line in affixes) await player.Commands!.Reply(line);
        var skills = ChampionSkills(player, m);
        if (skills.Count > 0) await player.Commands!.Reply("Skills: " + string.Join(", ", skills.Take(8)));
        await player.Commands!.Reply($"Domination capture: {(captureEnabled?.Invoke(player) == true ? "on" : "off")}.");
        await player.Commands!.Reply("Full stats: Alt+J (LECE champion panel).");
    }

    static string Report(Player player)
    {
        using var scope = ProjectileMutation(player, advance: false);
        var champion = Champion(player);
        bool enabled = captureEnabled?.Invoke(player) == true;
        if (champion is null)
            return $"{{\"Name\":\"\",\"Level\":0,\"Rarity\":\"\",\"Lines\":[],\"CaptureEnabled\":{(enabled ? "true" : "false")}}}";
        var m = champion.Monster;
        var e = m.Effects;
        var lines = new List<string> { "── 词缀 · Affixes ──" };
        foreach (var affix in champion.InheritedMods.Affixes)
            lines.Add(DescribeAffix(affix));
        if (lines.Count == 1) lines.Add("（无继承词缀）");

        var skills = ChampionSkills(player, m);
        lines.Add("── 技能 · Skills ──");
        if (skills.Count > 0) lines.AddRange(skills);
        else lines.Add("（无可用技能）");

        lines.Add("── 战斗属性 · Combat ──");
        lines.Add($"生命 {m.Life:N0} / {m.MaxLife:N0}");
        lines.Add($"能量护盾 {champion.Shield:N0} / {champion.MaximumShield:N0}");
        lines.Add($"伤害提高 {e[Stat.DamagePlusPct]:+0;-0;0}%");
        lines.Add($"攻击速度提高 {e[Stat.AttackSpeedPlusPct] + e[Stat.AttackAndCastSpeedPlusPct]:+0;-0;0}%");
        lines.Add($"施法速度提高 {e[Stat.BaseCastSpeedPlusPct] + e[Stat.AttackAndCastSpeedPlusPct]:+0;-0;0}%");
        lines.Add($"移动速度提高 {e.MovementPct:+0;-0;0}%");
        lines.Add($"物理减伤 {e.PhysicalReduction}%");
        lines.Add($"火焰抗性 {e.Resistance(DamageType.Fire):+0;-0;0}% (上限 {e.MaximumResistance(DamageType.Fire)}%)");
        lines.Add($"冰霜抗性 {e.Resistance(DamageType.Cold):+0;-0;0}% (上限 {e.MaximumResistance(DamageType.Cold)}%)");
        lines.Add($"闪电抗性 {e.Resistance(DamageType.Lightning):+0;-0;0}% (上限 {e.MaximumResistance(DamageType.Lightning)}%)");
        lines.Add($"混沌抗性 {e.Resistance(DamageType.Chaos):+0;-0;0}% (上限 {e.MaximumResistance(DamageType.Chaos)}%)");
        lines.Add($"隐藏生命加成 {champion.InheritedMods.Effects[MonsterModCatalog.MapHiddenLifeStat]:+0;-0;0}%");
        lines.Add($"隐藏伤害加成 {champion.InheritedMods.Effects[MonsterModCatalog.MapHiddenDamageStat]:+0;-0;0}%");
        lines.Add($"神龛数量 {champion.InheritedMods.ShrineBuffRows?.Count ?? 0}");

        var effects = champion.InheritedMods.Effects.Stats
            .Where(p => p.Value != 0)
            .OrderBy(p => Program.Stats.Name(p.Key))
            .Select(p => $"{Program.Stats.Name(p.Key)}: {p.Value:+0;-0;0}")
            .ToArray();
        if (effects.Length > 0)
        {
            lines.Add("── 继承效果 · Inherited stats ──");
            lines.AddRange(effects);
        }

        var wrapped = new List<string>(lines.Count);
        foreach (string line in lines) wrapped.AddRange(Wrap(line, MaxColumns));

        using var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("Name", m.Variety?.Name ?? "Champion");
            w.WriteNumber("Level", m.Level);
            w.WriteString("Rarity", m.Rarity.ToString());
            w.WriteBoolean("CaptureEnabled", enabled);
            w.WriteStartArray("Lines");
            foreach (string line in wrapped.Take(MaxLines)) w.WriteStringValue(line);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>Split long display lines so the client's fixed-height labels never wrap into the next row.</summary>
    static IEnumerable<string> Wrap(string line, int maxColumns)
    {
        int start = 0;
        while (start < line.Length)
        {
            int width = 0, i = start, split = -1;
            while (i < line.Length)
            {
                int w = CharColumns(line[i]);
                if (width + w > maxColumns) break;
                width += w;
                if (IsBreak(line[i])) split = i;
                i++;
            }
            if (i == line.Length)
            {
                yield return line[start..].TrimEnd();
                break;
            }
            int end = split > start + 1 ? split + 1 : i;
            yield return line[start..end].TrimEnd();
            start = end;
            while (start < line.Length && line[start] == ' ') start++;
        }
    }

    static bool IsBreak(char c) => c is ' ' or ',' or ';' or '，' or '、' or '；' or '：' or ')';
    static int CharColumns(char c) => c >= 0x2E80 ? 2 : 1;

    /// <summary>The champion's usable skills from its combat kit (plus scripted skill ids), named from ActiveSkills.</summary>
    static List<string> ChampionSkills(Player player, SpawnedMonster m)
    {
        var catalog = SkillsFor(player);
        var effects = new List<int>();
        void Add(int effect) { if (effect >= 0 && !effects.Contains(effect)) effects.Add(effect); }
        foreach (var entry in m.Kit) Add(entry.Effect);
        if (m.KitSource is { Effect: >= 0 }) Add(m.KitSource.Effect);
        foreach (var (effect, _) in m.SkillIds) Add(effect);
        if (effects.Count == 0 && m.Variety is { } variety)
            foreach (int effect in BossKits.Effects(catalog, variety, forSummon: true)) Add(effect);
        var result = new List<string>(effects.Count);
        foreach (int effect in effects)
        {
            string name = SkillName(catalog, effect);
            if (m.Kit.FirstOrDefault(k => k.Effect == effect) is { CooldownSeconds: > 0 } timed)
                name += $" (CD {timed.CooldownSeconds:0.#}s)";
            result.Add(name);
        }
        return result;
    }

    static string SkillName(SkillCatalog catalog, int effect)
    {
        var granted = ClientTables.TableOrNull("GrantedEffects");
        var active = ClientTables.TableOrNull("ActiveSkills");
        if (granted is not null && active is not null && effect >= 0 && effect < granted.Count
            && granted[effect].IntOrNull("ActiveSkill") is int a && a >= 0 && a < active.Count)
        {
            if (active[a].TextOrNull("DisplayedName") is { Length: > 0 } shown) return shown;
            if (active[a].TextOrNull("Id") is { Length: > 0 } id) return id;
        }
        return catalog.EffectId(effect) ?? $"Effect {effect}";
    }

    /// <summary>Human-readable affix line from its Mods.dat row and values (Stats.dat names).</summary>
    static string DescribeAffix(ItemMod mod)
    {
        var row = Program.Items.Mods.ByHash(mod.Hash);
        if (row is null) return Program.Items.Mods.Describe(mod);
        var parts = new List<string>();
        for (int i = 0; i < row.Stats.Count && i < mod.Values.Count; i++)
        {
            int value = mod.Values[i];
            if (value == 0) continue;
            parts.Add($"{Program.Stats.Name(row.Stats[i].Id)} {value:+0;-0;0}");
        }
        if (parts.Count == 0) return row.Name.Length > 0 ? row.Name : row.Id;
        string text = string.Join("，", parts);
        return row.Name.Length > 0 && row.Name != row.Id ? $"{row.Name}：{text}" : text;
    }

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

    static byte[] Encode(string json)
    {
        byte[] channel = Encoding.UTF8.GetBytes(Channel);
        byte[] type = Encoding.UTF8.GetBytes(ReportType);
        byte[] body = Encoding.UTF8.GetBytes(json);
        byte[] result = new byte[22 + channel.Length + type.Length + body.Length];
        Span<byte> span = result;
        BinaryPrimitives.WriteUInt32BigEndian(span, 0x4E4D4F44);
        BinaryPrimitives.WriteUInt16BigEndian(span[4..], 1);
        int pos = 6;
        BinaryPrimitives.WriteUInt16BigEndian(span[pos..], (ushort)channel.Length); pos += 2;
        channel.CopyTo(span[pos..]); pos += channel.Length;
        BinaryPrimitives.WriteUInt16BigEndian(span[pos..], (ushort)type.Length); pos += 2;
        type.CopyTo(span[pos..]); pos += type.Length;
        BinaryPrimitives.WriteUInt32BigEndian(span[pos..], (uint)body.Length); pos += 4;
        body.CopyTo(span[pos..]); pos += body.Length;
        BinaryPrimitives.WriteInt64BigEndian(span[pos..], Interlocked.Increment(ref sequence));
        return result;
    }
}
