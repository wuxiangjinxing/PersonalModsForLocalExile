# PersonalModsForLocalExile

Personal [LocalExile](https://github.com/LocalExile/LocalExile) mods, published as a
[community catalogue collection](https://github.com/LocalExile/Archives/blob/main/catalogue/AUTHORS.md)
(`mods.json` + `mods/<id>/`, discovered automatically through the `localexile-mod` topic).

| Mod | Folder | Version | Description |
|---|---|---|---|
| Mercenary: Tuning (`merc-no-penalty`) | [`mods/merc-no-penalty/`](mods/merc-no-penalty/) | 1.4.0 | Removes the Luminary *Noble Blood* permanent-mercenary damage penalty, and mirrors reserve permanent mercenaries as shadow mercenaries that follow and fight with you. |
| Quest Gems: All Classes (`quest-gems-all-classes`) | [`mods/quest-gems-all-classes/`](mods/quest-gems-all-classes/) | 1.1.0 | Lets every class pick any skill gem a quest offers to any class, sorted by gem colour. |
| Domination (`domination`) | [`mods/domination/`](mods/domination/) | 2.1.0 | Scion only: Dominating Blow / Absolution raises a marked enemy as a permanent champion. Toggle capture off to heal the current champion on marked enemy deaths. Requires [core hooks](mods/domination/core-hooks.patch) (or [core-hooks-dev.patch](mods/domination/core-hooks-dev.patch) on Dev baseline `c6590591b0`). |
| Remote Stash (`remote-stash`) | [`mods/remote-stash/`](mods/remote-stash/) | 1.0.3 | Adds an Open Stash button to the inventory toolbar, letting you access your personal stash from any area; `/stash [open\|close\|toggle]` also works. |
| LECE CJK Font (`lece-cjk-font`) | [`mods/lece-cjk-font/`](mods/lece-cjk-font/) | 1.0.5 | Native client-only mod that merges a Simplified Chinese TrueType font into LECE's default ImGui font so Chinese text in the Mod Configuration Menu renders instead of `?`. `loadBefore` keeps it ahead of mods that register standalone overlay fonts. |

Each script mod folder keeps its own `mod.json`, `Server/` sources, README, settings and
packaging files. See the README inside each folder for how the mod works, its settings and
commands. `lece-cjk-font` is a native client-only mod: it has no `Server/` or `mods.json`
catalogue entry — see [Installing](#installing) for its build and deployment layout.

## Releases

Every mod is published as a GitHub release on this repository, tagged `<id>-v<version>`
with a script-mod ZIP `<id>-<version>.zip` (the files inside the ZIP sit at its top level):

| Mod | Release tag | ZIP asset |
|---|---|---|
| `merc-no-penalty` 1.4.0 | `merc-no-penalty-v1.4.0` | `merc-no-penalty-1.4.0.zip` |
| `quest-gems-all-classes` 1.1.0 | `quest-gems-all-classes-v1.1.0` | `quest-gems-all-classes-1.1.0.zip` |
| `domination` 2.1.0 | `domination-v2.1.0` | `domination-2.1.0.zip` |

To publish an update: bump `version` in the mod's `mod.json` and in `mods.json`, commit, tag
`<id>-v<version>`, push, build the ZIP from the tagged commit and attach it to a published
stable GitHub release with that tag.

## Installing

Script mods are compiled by the Gateway at runtime. In Waypoint, install the mod from the
community catalogue; or copy a mod folder / unzip a release package to
`<LocalExile>/Mods/Binaries/<mod id>/`, then restart the Gateway (or use `/mod_reload <mod id>`).

`domination` also needs the core changes described in its README; the prebuilt Gateway/Game
DLLs are not included in its ZIP.

`lece-cjk-font` is a native client mod (`IClientMod`), not a Gateway script mod. Build
`mods/lece-cjk-font/Client/LeceCjkFont.Client.csproj` (net10.0, referencing your local
`LocalExile.Client.Sdk.dll`), then put `lece-cjk-font.Client.dll`, `mod.json` and a pure
TrueType Simplified Chinese font named `Deng.ttf` (for example copied from
`C:/Windows/Fonts/Deng.ttf`; the 16 MB system font is not committed here) together in
`<LocalExile>/Client/Mods/lece-cjk-font/` and restart the client. Its `loadBefore` ordering
must be kept so the CJK glyphs merge into the default ImGui font rather than a font
registered by another mod.

The `.github/workflows` files inside `mods/merc-no-penalty/` and
`mods/quest-gems-all-classes/` are kept from their standalone repositories and assume the
mod is at the repository root, so they do not run from this collection as-is.
