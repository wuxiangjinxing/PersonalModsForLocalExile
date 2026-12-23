using System;
using System.Runtime.CompilerServices;
using GameServer.Modding;

// Domination: when a Scion (Characters.dat row 2) uses Dominating Blow or Absolution, including the alternate
// versions, the enemy that dies while marked is raised as a permanent minion of its own
// monster type instead of a sentinel, keeping its modifiers, name modifiers and rarity. Unique enemies can be
// marked and raised too. The rule is handed to the core hit-summon code through GameEvents.HitSummonRules.
public sealed class DominationMod : IMod
{
    const int ScionRow = 2;
    const string SaveKey = "domination.capture";
    static readonly HitSummonRule CaptureRule = new(SameSpecies: true, Permanent: true, InheritMods: true, InheritRarity: true, AllowUnique: true)
    {
        // Enemy-only reward modifiers (drops, experience, flask charges) are stripped from the raised champion.
        FilterEnemyOnlyMods = true
    };
    // Capture off keeps the same-species/permanent identity so an existing champion still survives a save/load
    // (the core re-asks this rule for Permanent during HitSummonRestoreDefinition), but stops capturing new monsters.
    static readonly HitSummonRule PausedRule = new(SameSpecies: true, Permanent: true, InheritMods: true, InheritRarity: true, AllowUnique: true)
    {
        SuppressCapture = true,
        HealChampionOnKillPct = 10,
        FilterEnemyOnlyMods = true
    };
    sealed class CaptureState(bool enabled)
    {
        public volatile bool Enabled = enabled;
    }
    readonly ConditionalWeakTable<Player, CaptureState> states = new();

    CaptureState State(Player player) => states.GetValue(player, p =>
        new CaptureState(CharacterSaves.ModuleData(Program.CharacterName(p), SaveKey) != "off"));

    public bool CaptureEnabled(Player player) => State(player).Enabled;

    public bool SetCapture(Player player, bool? enabled)
    {
        if (player.Character.ClassRow != ScionRow) return State(player).Enabled;
        var state = State(player);
        lock (state)
        {
            bool next = enabled ?? !state.Enabled;
            if (next != state.Enabled)
            {
                string name = Program.CharacterName(player);
                CharacterSaves.ChangeModuleData(name, SaveKey, _ => next ? "on" : "off");
                state.Enabled = next;
                Saves.FlushSession(name, player.Character.Account, player.Character.League);
            }
            return state.Enabled;
        }
    }

    static bool IsDominationSkill(string? effect) =>
        effect is not null && (effect.StartsWith("DominatingBlow", StringComparison.Ordinal)
            || effect.StartsWith("Absolution", StringComparison.Ordinal)
            || effect is "VaalDomination" or "VaalAbsolution");

    public void Load(IModContext mod)
    {
        ChampionPanel.Register(mod.Manifest.Id, CaptureEnabled, SetCapture);
        GameEvents.HitSummonRules.Add(mod.Manifest.Id, (player, effect) =>
            player.Character.ClassRow == ScionRow && IsDominationSkill(effect)
                ? (effect is "VaalDomination" or "VaalAbsolution" || State(player).Enabled ? CaptureRule : PausedRule)
                : null);
        GameEvents.Command(mod.Manifest.Id, "domination", "/domination [on|off|status|toggle]", Command);
    }

    async Task Command(Player player, string[] args)
    {
        if (player.Character.ClassRow != ScionRow)
        {
            await player.Commands!.Reply("Domination capture is available to Scions.");
            return;
        }
        string action = args.Length == 0 ? "toggle" : args[0].ToLowerInvariant();
        if (args.Length > 1 || action is not ("on" or "off" or "status" or "toggle"))
        {
            await player.Commands!.Reply("Use /domination [on|off|status|toggle].");
            return;
        }
        bool enabled = action == "status" ? CaptureEnabled(player)
            : SetCapture(player, action switch { "on" => true, "off" => false, _ => null });
        await player.Commands!.Reply($"Domination capture: {(enabled ? "on" : "off")}.");
    }
}
