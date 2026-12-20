# PersonalModsForLocalExile

Personal [LocalExile](https://github.com/LocalExile/LocalExile) mods, one folder per mod.

| Mod | Folder | Version | Description |
|---|---|---|---|
| Mercenary: Tuning (`merc-no-penalty`) | [`merc-no-penalty/`](merc-no-penalty/) | 1.4.0 | Removes the Luminary *Noble Blood* permanent-mercenary damage penalty, and mirrors reserve permanent mercenaries as shadow mercenaries that follow and fight with you. |
| Quest Gems: All Classes (`quest-gems-all-classes`) | [`quest-gems-all-classes/`](quest-gems-all-classes/) | 1.1.0 | Lets every class pick any skill gem a quest offers to any class, sorted by gem colour. |
| Domination (`domination`) | [`domination/`](domination/) | 2.0.0 | Scion only: Dominating Blow / Absolution (including alternate and Vaal versions) raises a slain marked enemy — Unique included — as a permanent minion of its own monster type, with a single champion slot and 15-second self-reform. Pure server mod; requires the core hooks in [`domination/core-hooks.patch`](domination/core-hooks.patch). |

Each mod folder keeps its own `mod.json`, `Server/` sources, README, settings and packaging
files. See the README inside each folder for how the mod works, its settings and commands.

## Installing

Script mods are compiled by the Gateway at runtime. Copy a mod folder to
`<LocalExile>/Mods/Binaries/<mod id>/` (at minimum its `mod.json`, `settings.json` and
`Server/` sources), or unzip a release package there, then restart the Gateway (or use
`/mod_reload <mod id>`).

`domination` also needs the core changes listed in its README; the prebuilt Gateway/Game
DLLs are not included here.

The `.github/workflows` files inside `merc-no-penalty/` and `quest-gems-all-classes/` are
kept from their standalone repositories and assume the mod is at the repository root, so
they do not run from this monorepo as-is.
