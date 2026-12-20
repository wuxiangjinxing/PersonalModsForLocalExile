# Mercenary: Tuning

A LocalExile script mod that adds two permanent-mercenary tweaks:

1. **No damage penalty** — removes the *Noble Blood* damage penalty on a Luminary's permanent mercenary (and its minions). Works for every class and ascendancy, whether or not Noble Blood is allocated.
2. **Reserve mercenaries as shadows** — the core can field only one permanent mercenary at a time. While your mercenary companion is with you in a combat area, each other hired permanent mercenary on your roster (alive, not the invited follower) is mirrored as a shadow mercenary that follows and fights for you: the same class, build, level, name, rolled skills and supports, and the gear actually equipped in its own roster inventory, rebuilt with the game's mercenary combat kit and ally AI. A shadow left far behind is teleported back beside you like the native companion.

Temporary mercenaries and everything else on the player are untouched by feature 1.

## How it works

**Damage penalty.** The drawback is a negative value on player stat `PermanenetMercenaryDamagePlusPctFinalAndMinionDamagePlusPctFinalFromLuminary`. Zeroing it in `GameEvents.PlayerStatSources` makes the whole chain resolve to full damage.

**Shadow mercenaries.** Once a mercenary companion is present in a combat area (outside towns/hideouts), the mod reads the character's roster with `MercenaryModule.LoadRoster(player)` and takes the reserve permanent members: roster keys 0..2 that are alive and are not the currently invited follower (while a temporary recruit, key 3, is out, every permanent member is reserve). Up to `shadowCount` of them are mirrored, lowest key first. Each shadow is rebuilt from that member's own record, not rolled fresh: `MercenaryTables.ClassOf` / `BuildOf` and its `AlliedPath`, the record's level, name (`FormatName` of its name hashes) and `Skills` with supports; the actual items in its `Mercenary1..3` inventory row (`Game.ItemsOf(player).Items(...)`) feed `MercenaryEquipment.VisualsFromItems` (looks) and `ComputeStats` (life, energy shield, defences, mods, client stats); `BossKits.KitFromEffects(keepUnshaped: true)` with the melee fallback plus `MercenaryActorSkills.RemapKit` / `Build` turn its rolled skills into its combat kit and actor skills. It is spawned with `Game.SpawnMonster(..., friendly: true, instanceOwned: true, ownedKit: kit, ownedSkills: ...)` as an instance-owned `AlliedFighter` carrying the allied-companion markers, `Aggro` and `NoRewards`, and bound to the player with `Game.SetAllyLeader`, so the game's monster AI follows the player and fights nearby enemies with the mercenary kit. Every swing the AI orders is put on cooldown with `BossKits.Consume` so the kit rotates through the mercenary's abilities. `instanceOwned: true` matters: with a plain `owned` callback the spawn would be classified as a player minion (`OwnerId = player.Id`) without a `PlayerMinions` entry, and the AI pass would skip it entirely (no following, no attacks). A shadow that is left more than 70 cells behind, is not getting closer for 3 seconds and is not busy attacking is teleported back beside the player with `InstanceProtocol.Teleport` (the same catch-up a native companion gets). They despawn automatically when the player leaves the area, and nothing spawns if the roster has no reserve permanent mercenary. They are **not** native companions: no equipment UI, no Link support, no Luminary passives, and they do not consume a roster slot. They are friendly monsters with `NoRewards` set, so they drop nothing.

No reflection, runtime patching or client changes are used.

## Settings

Editable in Waypoint or in `data/mods/merc-no-penalty.json`:

| Setting | Default | Effect |
|---|---|---|
| `enabled` | on | Master switch for the mod. |
| `shadowAllies` | on | Spawn the shadow mercenaries at all (only while a mercenary companion is present). |
| `shadowCount` | 2 | Maximum reserve mercenaries mirrored per combat area (0–6). |

Changing a setting reloads the mod and takes effect immediately.

## Commands

- `/shadows` — reports how many shadow mercenaries are alive.

## Compatibility

Written against LocalExile **0.9.1-beta** (`GameEvents.PlayerStatSources`, `GameEvents.AreaTick`). The package workflow is pinned to the same release commit; see `.github/workflows/release.yml`.

## Install

Use Waypoint's Browse panel, or extract the release ZIP into `Mods/Binaries/merc-no-penalty/`. In game, `/mod` lists loaded mods and `/mod_reload merc-no-penalty` reloads after a change.

## Build and release

This is a script mod: the Gateway compiles the loose `.cs` files in `Server/` at load time, so no local .NET SDK is required to run it. The `tools/` project exists only for local compile checks and uses `LocalExileRoot` to find the game source:

```bash
dotnet build tools/merc-no-penalty.csproj -c Release -p:Precompile=false \
  -p:LocalExileRoot="<path to LocalExile source>"
```

To build the release package, install Git, Python and the .NET 10 SDK, clone `LocalExile` alongside this folder, then run `python package.py --server ../LocalExile`. The workflow **Check and draft mod release** does the same in GitHub and validates the package with the Archives checker.

To publish:

1. Push this folder to a fresh public GitHub repository (not a fork), keeping `.github` and `.gitignore`.
2. Run **Actions → Check and draft mod release → Run workflow** for a practice build.
3. Tag the tested commit `merc-no-penalty-v1.4.0` and push the tag.
4. In the draft release, test the attached `merc-no-penalty-1.4.0.zip`, keep its `.zip.sha256`, and publish a stable release.
5. Under **About**, add the GitHub topic `localexile-mod` so Archives lists it in Waypoint.

For updates, bump `version` in `mod.json`, commit, push and tag again. Never move a published tag or replace its ZIP.

[Modding API](https://github.com/LocalExile/LocalExile/blob/main/Agents/docs/dev/modding.md) · [Discovery rules](https://github.com/LocalExile/Archives/blob/main/catalogue/AUTHORS.md)
