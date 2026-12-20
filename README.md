# PersonalModsForLocalExile

Personal [LocalExile](https://github.com/LocalExile/LocalExile) mods, published as a
[community catalogue collection](https://github.com/LocalExile/Archives/blob/main/catalogue/AUTHORS.md)
(`mods.json` + `mods/<id>/`, discovered automatically through the `localexile-mod` topic).

| Mod | Folder | Version | Description |
|---|---|---|---|
| Mercenary: Tuning (`merc-no-penalty`) | [`mods/merc-no-penalty/`](mods/merc-no-penalty/) | 1.4.0 | Removes the Luminary *Noble Blood* permanent-mercenary damage penalty, and mirrors reserve permanent mercenaries as shadow mercenaries that follow and fight with you. |
| Quest Gems: All Classes (`quest-gems-all-classes`) | [`mods/quest-gems-all-classes/`](mods/quest-gems-all-classes/) | 1.1.0 | Lets every class pick any skill gem a quest offers to any class, sorted by gem colour. |
| Domination (`domination`) | [`mods/domination/`](mods/domination/) | 2.0.0 | Scion only: Dominating Blow / Absolution (including alternate and Vaal versions) raises a slain marked enemy — Unique included — as a permanent minion of its own monster type, with a single champion slot and 15-second self-reform. Pure server mod; requires the core hooks in [`mods/domination/core-hooks.patch`](mods/domination/core-hooks.patch). |

Each mod folder keeps its own `mod.json`, `Server/` sources, README, settings and packaging
files. See the README inside each folder for how the mod works, its settings and commands.

## Releases

Every mod is published as a GitHub release on this repository, tagged `<id>-v<version>`
with a script-mod ZIP `<id>-<version>.zip` (the files inside the ZIP sit at its top level):

| Mod | Release tag | ZIP asset |
|---|---|---|
| `merc-no-penalty` 1.4.0 | `merc-no-penalty-v1.4.0` | `merc-no-penalty-1.4.0.zip` |
| `quest-gems-all-classes` 1.1.0 | `quest-gems-all-classes-v1.1.0` | `quest-gems-all-classes-1.1.0.zip` |
| `domination` 2.0.0 | `domination-v2.0.0` | `domination-2.0.0.zip` |

To publish an update: bump `version` in the mod's `mod.json` and in `mods.json`, commit, tag
`<id>-v<version>`, push, build the ZIP from the tagged commit and attach it to a published
stable GitHub release with that tag.

## Installing

Script mods are compiled by the Gateway at runtime. In Waypoint, install the mod from the
community catalogue; or copy a mod folder / unzip a release package to
`<LocalExile>/Mods/Binaries/<mod id>/`, then restart the Gateway (or use `/mod_reload <mod id>`).

`domination` also needs the core changes described in its README; the prebuilt Gateway/Game
DLLs are not included in its ZIP.

The `.github/workflows` files inside `mods/merc-no-penalty/` and
`mods/quest-gems-all-classes/` are kept from their standalone repositories and assume the
mod is at the repository root, so they do not run from this collection as-is.
