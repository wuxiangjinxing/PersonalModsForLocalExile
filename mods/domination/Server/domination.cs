using System;

// Domination: when a Scion (Characters.dat row 2) uses Dominating Blow or Absolution - including the alternate
// ("of Inspiring") and Vaal versions - the enemy that dies while marked is raised as a permanent minion of its own
// monster type instead of a sentinel, keeping the enemy's modifiers, name modifiers and rarity. Unique enemies can be
// marked and raised too. The rule is handed to the core hit-summon code through GameEvents.HitSummonRules.
public sealed class DominationMod : IMod
{
    const int ScionRow = 2;

    static bool IsDominationSkill(string? effect) =>
        effect is not null && (effect.StartsWith("DominatingBlow", StringComparison.Ordinal)
            || effect.StartsWith("Absolution", StringComparison.Ordinal)
            || effect is "VaalDomination" or "VaalAbsolution");

    public void Load(IModContext mod) =>
        GameEvents.HitSummonRules.Add(mod.Manifest.Id, (player, effect) =>
            player.Character.ClassRow == ScionRow && IsDominationSkill(effect)
                ? new HitSummonRule(SameSpecies: true, Permanent: true, InheritMods: true, InheritRarity: true, AllowUnique: true)
                : null);
}
