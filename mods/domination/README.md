# Domination (`domination`)

A LocalExile server-side script mod for the **Scion** (Characters.dat row 2), with an
optional LECE client panel for inspecting the captured champion.

When a Scion uses **Dominating Blow** or **Absolution**, including the alternate
("of Inspiring") versions, a marked enemy that dies is raised as a **permanent
minion of the defeated enemy's own monster type**, instead of the skill's sentinel.
The Vaal skills use the game's separate ascension mechanic to upgrade an existing minion.

## Rules

- **Class:** only a Scion gets this rule; every other class keeps the game's original
  Dominating Blow / Absolution behaviour.
- **Same species:** the minion uses the slain enemy's monster type and appearance.
- **Inheritance:** it keeps the enemy's combat monster modifiers, name modifiers and rarity
  (Unique enemies can be marked and raised too). Enemy-only reward stats — item drops,
  experience, flask charge grants and loot modifiers — are stripped at capture time so the
  champion only inherits stats that matter in combat.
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
- **Champion attributes panel:** with the LECE client half installed, press **Alt+J** to open
  the in-game panel showing the champion's name, level, rarity, inherited affixes, the skills
  it can use that have a localized `DisplayedName` and are not the basic Default Attack (with
  cooldowns where applicable), current life/energy shield, attack/cast/movement speed,
  resistances, physical reduction, hidden scaling, shrine buffs and every non-zero inherited
  stat. The client wraps long lines with a conservative per-glyph pixel estimate: affix, skill
  and combat rows stay compact (one line, the original 28/29 px layout), while inherited-stat
  rows reserve two text lines of height (58/60 px) so native wrapping can never overlap the
  next row; pagination is computed from the actual row heights. In inherited-stat rows the stat
  name and its value are rendered as two colors (light blue name, bright gold value). The panel
  has Previous/Next paging, Refresh, a **Capture: ON/OFF** button that toggles the same capture
  switch as `/domination` (Scions only), and Close (button labels switch to Chinese — 上一页 / 下一页
  / 刷新 / 捕获：开·关 / 关闭 — when the game or Windows UI language is Chinese, including a
  localized client with `language=en`); it closes and clears its cached report on
  area change or disconnect, and requests a fresh snapshot every time it is opened. `/champion`
  prints a short summary plus the capture state in chat and reminds you of the hotkey.
- **Capture switch:** Scions can use `/domination on`, `/domination off`,
  `/domination status`, or `/domination` to toggle. The setting is saved per
  character and defaults to on. While off, existing champions keep fighting and
  can reform. New captures, including enemies already marked, are blocked.
  The skills still deal damage normally. When an enemy dies while marked by either
  skill, the existing living champion recovers 10% of its maximum life, subject to
  normal recovery restrictions. Each enemy triggers recovery at most once per player.
  No champion is created if none is alive. Marks created while off cannot capture
  an enemy after switching back on. Vaal ascension of an eligible existing champion
  remains available while capture is off.

The mod registers a capture rule through `GameEvents.HitSummonRules` and a
character chat command. The generic core hooks
that implement the rule live in the LocalExile source tree and are included for reference
in [`core-hooks.patch`](core-hooks.patch).

## Files

- `mod.json` — mod manifest (id `domination`, version 2.3.0, `kind: script`, depends `Game`,
  optional `nativeClient` describing the LECE plugin).
- `DominationContract.cs` — shared wire records (`ChampionRequest`, `ChampionReport`) compiled
  into both the server scripts and `domination.Client.dll`.
- `Server/domination.cs` — the mod script (capture rule and `/domination` command).
- `Server/ChampionPanel.cs` — the LECE `HostRuleset 0xA0` bridge that answers champion reports
  and `/champion`.
- `Client/DominationClient.cs` + `Client/Domination.Client.csproj` + `Client/Directory.Build.props`
  — the LECE client plugin that draws the Alt+J panel.
- `core-hooks.patch` — diff of the core changes in LocalExile-source (base
  `52c6abe68213558716ecbf028baaced60bdbeee1`, upstream `main` on 2026-12-23) required by this mod.
- `core-hooks-dev.patch` — full core patch for the newer Dev baseline
  `c6590591b0` (upstream `main` on 2027-01-02), including Dev-compatible
  `CreateWithHeld`, shared champion summon slots, Soul Link champion diversion,
  Scion champion rules and the `MonsterMods.GetDelegate` `[JsonIgnore]` fix. Use this
  instead of `core-hooks.patch` when your LocalExile source tree is on `c6590591b0`.
- `core-hooks-4069a1d.patch` — previous full core patch for the older
  `4069a1d2c9633117458759676ef5ed8f7b8a3d65` (v0.9.1-beta) baseline, kept for source trees that
  still use it.
- `sql/` — `client.db` migrations that add the Domination gem/skill and the Noble Blood
  passive-granted version (with a Chinese text override). See "Client database migrations" below.

## Core requirements

`mod.json` declares a dependency on `Game`, but the generic hooks this mod uses are not in
upstream LocalExile. Apply `core-hooks.patch` to your LocalExile source tree first. The full
patch is made against upstream `main` commit `52c6abe` and touches only
`src/GameServer.Gateway`, `Modules/Core/Game` and the modding documentation:

```sh
cd <LocalExile-source>
git apply --check <path/to/PersonalModsForLocalExile>/mods/domination/core-hooks.patch
git apply <path/to/PersonalModsForLocalExile>/mods/domination/core-hooks.patch
```

If your local source tree is still on the older `4069a1d` (v0.9.1-beta) baseline, either update
to `52c6abe` first and apply `core-hooks.patch`, or apply `core-hooks-4069a1d.patch` instead.
`git apply --3way` against a newer `main` is not supported; if `git apply --check` reports
conflicts, verify that your tree matches the pinned baseline above.

For a Dev source tree on upstream `main` commit `c6590591b0`, use
[`core-hooks-dev.patch`](core-hooks-dev.patch) instead:

```sh
cd <LocalExile-Dev>
git apply --check <path/to/PersonalModsForLocalExile>/mods/domination/core-hooks-dev.patch
git apply <path/to/PersonalModsForLocalExile>/mods/domination/core-hooks-dev.patch
```

The two full patches are alternatives for their pinned baselines, not cumulative.

If your source tree already has an earlier version of the Domination core hooks, apply the
incremental patches in the order listed below instead of the full patch.

Then rebuild `GameServer.Gateway.dll` and `game.dll`, and copy them to
`<LocalExile>/app/GameServer.Gateway.dll` and
`<LocalExile>/Modules/Core/Game/bin/game.dll` respectively. No client bundle or dat patch is
needed; the optional attributes panel uses LECE (`LocalExile-ClientExtender`) and its bundled
SDK.

## Installing the mod

Copy this folder to `<LocalExile>/Mods/Binaries/domination/` and restart the Gateway
(or run `/mod_reload domination`). No settings file is required.

For the **Alt+J champion attributes panel** (optional, requires LECE 1.7.0+ on build
3.29.3d / 3.29.3c): build `Client/Domination.Client.csproj` — it outputs `domination.Client.dll`
and a copy of `mod.json` into `<LocalExile>/Client/Mods/domination/` (override the install
location with `-p:LocalExileSdkPath=...` or `-p:ModClientOutput=...` when building on another
machine). Then enable `domination` in the client's LECE mod list and restart the client.
The server half works without the client plugin; `/champion` remains available as a chat
fallback.

### Client database migrations

The Domination gem/skill data and the Noble Blood passive-granted skill are added to `client.db`
by three SQL migrations in [`sql/`](sql/). Copy all three files into
`<LocalExile>/sql/updates/client_fixes/` (keep the exact filenames — `SqlUpdater` runs them in
filename order and records them in the `updates` table on Gateway start):

1. `2026_12_20_domination_skill.sql` — installs the obtainable Domination gem on otherwise unused
   `SkillGemReplicate` rows (Siosa / Lilly Roth vendors and gem index).
2. `2026_12_20_domination_passive_grant.sql` — restores the Replicate chain, removes the vendor
   routes and rehosts Domination on unused `Slice And Dice` rows as a level-20 passive grant from
   `AscendancyLuminary9_` (Noble Blood). **Run this after (or instead of) the gem migration.**
3. `2026_12_20_domination_passive_grant_zh.sql` — Chinese `DisplayedName` (`支配`) and
   `Description` for the passive-granted skill; must run last.

All three are applied in filename order on a fresh Dev `client.db`; migration 2 supersedes the
gem route installed by migration 1, and migration 3 supplies the Chinese text.

### Experimental species modifier inheritance

The full core patch includes the species modifier change. For a source tree that
already has the previous Domination core patch, apply
[`species-inheritance.patch`](species-inheritance.patch) instead. Rebuild
`GameServer.Gateway.dll` and `game.dll` after applying it.

This retains the rolled passive species and area-tier modifiers separately from
map and encounter effects. A same-species capture in the endgame tier inherits
those retained rolls. Campaign captures retain their previous behaviour.
Previously saved monsters without the new data may need to be spawned again.

### Map boss scaling snapshot

Same-species captures of map bosses retain the hidden life and damage scaling
from the boss at capture time. The snapshot is saved with the champion and
is reused on reform and area changes. Other map, shrine and encounter bonuses
are not retained. Existing champions must be captured again to obtain it.

For a source tree with the previous core patch already applied, apply
[`map-boss-snapshot.patch`](map-boss-snapshot.patch) after the species
inheritance patch. The full core patch includes both changes. Rebuild and
deploy both core DLLs as described above.

### Shrine inheritance

Same-species captures retain the monster shrine buff stats recorded on the
captured enemy. These are saved with the champion. Existing champions need to
be captured again. Special shrine daemons and invulnerability are outside the
supported monster shrine pool.

For an already patched source tree, apply
[`shrine-inheritance.patch`](shrine-inheritance.patch) after
`map-boss-snapshot.patch`, then rebuild both core DLLs. The full core patch
includes this change. Shrine visuals and individual stat effects require
in-game verification.

### Map combat modifier inheritance

Same-species captures snapshot supported combat stats granted by the current
map, including explicit boss bonuses where applicable. These are retained
with the champion. Loot bonuses and special encounter mechanics are excluded.
Some map mechanics use separate runtime systems and are not covered by this
stat snapshot. Individual effects require in-game verification.

For an already patched source tree, apply
[`map-mod-inheritance.patch`](map-mod-inheritance.patch) after
`shrine-inheritance.patch`, then rebuild both core DLLs. The full core patch
includes this change.

### Enemy-only stat filtering

A captured champion never dies for loot or experience, so reward-only stats
(drop quantity/rarity, experience, flask charge grants, loot modifiers, etc.)
are removed from the inherited mods and effects at capture time; mixed mods
keep their combat stat slots. The champion's usable skills are shown in the
Alt+J panel and `/champion` chat summary. Existing champions must be captured
again to drop previously inherited reward stats.

For an already patched source tree, apply
[`enemy-only-stats.patch`](enemy-only-stats.patch) after
`map-mod-inheritance.patch`, then rebuild both core DLLs. The full core patch
includes this change.
