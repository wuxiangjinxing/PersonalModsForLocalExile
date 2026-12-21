# Domination (`domination`)

A LocalExile pure server-side script mod for the **Scion** (Characters.dat row 2).

When a Scion uses **Dominating Blow** or **Absolution**, including the alternate
("of Inspiring") versions, a marked enemy that dies is raised as a **permanent
minion of the defeated enemy's own monster type**, instead of the skill's sentinel.
The Vaal skills use the game's separate ascension mechanic to upgrade an existing minion.

## Rules

- **Class:** only a Scion gets this rule; every other class keeps the game's original
  Dominating Blow / Absolution behaviour.
- **Same species:** the minion uses the slain enemy's monster type and appearance.
- **Inheritance:** it keeps the enemy's monster modifiers, name modifiers and rarity
  (Unique enemies can be marked and raised too).
- **Permanent:** the minion has no duration and is saved across area changes and relogs.
- **Level:** the raised minion keeps the defeated enemy's level (a level-1 monster in a
  level-1 area does not rise as a level-12/28 minion).
- **Single champion slot:** only **one** same-species minion is kept at a time. Dominating
  a new enemy replaces the previous one (regardless of which of the skills raised it). For
  Scions, Absolution no longer refreshes the oldest sentinel at the limit, and the game's
  25% chance to summon a sentinel straight from hitting a Unique (Rare for Absolution) is
  disabled: a champion is only raised from an enemy killed while marked.
- **Self-reform:** if the champion is killed by enemies, it reforms at the owner's side
  after **15 seconds** with its original species, rarity, modifiers and level; it also
  survives area changes and relogs while waiting.
- **HUD:** the champion is published as an owned minion in the top-left minion roster.
- **Capture switch:** Scions can use `/domination on`, `/domination off`,
  `/domination status`, or `/domination` to toggle. The setting is saved per
  character and defaults to on. While off, existing champions keep fighting and
  can reform. New captures, including enemies already marked, are blocked.
  The skills still deal damage normally. When an enemy dies while marked by either
  skill, the existing living champion recovers 10% of its maximum life, subject to
  normal recovery restrictions. Each enemy triggers recovery at most once per player.
  No champion is created if none is alive. Marks created while off cannot capture
  an enemy after switching back on. Vaal ascension is also blocked while off.

The mod registers a capture rule through `GameEvents.HitSummonRules` and a
character chat command. The generic core hooks
that implement the rule live in the LocalExile source tree and are included for reference
in [`core-hooks.patch`](core-hooks.patch).

## Files

- `mod.json` — mod manifest (id `domination`, version 2.1.0, `kind: script`, depends `Game`).
- `Server/domination.cs` — the mod script.
- `core-hooks.patch` — diff of the core changes in LocalExile-source (base
  `4069a1d2c9633117458759676ef5ed8f7b8a3d65` / v0.9.1-beta) required by this mod.

## Core requirements

Apply `core-hooks.patch` to the LocalExile source tree (it changes only
``src/GameServer.Gateway`, `Modules/Core/Game` and the modding documentation) and rebuild
`GameServer.Gateway.dll` and `game.dll`, then copy them to `app/` and
`Modules/Core/Game/bin/` respectively. No client data, bundle or client mod is needed.

## Installing the mod

Copy this folder to `<LocalExile>/Mods/Binaries/domination/` and restart the Gateway
(or run `/mod_reload domination`). No settings file is required.
