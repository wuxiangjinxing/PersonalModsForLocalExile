# Quest Gems: All Classes

A LocalExile server mod that lets every class choose **any skill gem a quest offers**,
instead of only the gems listed for that class. If a quest gives witches freezing pulse and
rangers split arrow, every class now sees both (all options, deduplicated), arranged by gem
colour: red, green, blue, white.

This is a server-only script mod: no client DLL, no new skills, no commands.

## How it works

LocalExile builds quest reward choices in `QuestRewardCatalog.Choices(row, classRow)`. A
choice is offered when its `Characters` column (from the client table `QuestRewards`) is
empty **or** contains the current class row. That column is the entire class restriction —
there is no second filter in the client (the server sends the finished reward grid).

On load this mod publishes a `ClientTables.ApplyOverlay` copy of the `QuestRewards` table
where:

- `Characters` is cleared to `[]` on every row, so `Choices()` keeps every choice for every
  class;
- the extra per-class copies of the same gem are collapsed into one choice (keyed by
  `RewardOffer` + `Reward` + the mode column `__col16`, so normal-only and ruthless-only
  rewards stay distinct);
- within each offer the surviving choices are reordered by gem colour using
  `SkillGems.GemColour`: **red** (strength), **green** (dexterity), **blue** (intelligence),
  **white** (no attribute); gems of one colour are ordered by name. Non-gem rewards (flasks,
  gear, books, ...) follow after the gems in their original order. The reward window packs
  choices row by row in `QuestRewardCatalog.Choices` order, i.e. the `QuestRewards` row order
  of an offer, so the sorted rows produce the sorted reward grid.

It applies to normal and Ruthless (HardMode) leagues alike: `QuestRewardCatalog.Load`
keeps the mode rows matching the league (`__col16` 0/1 for normal, 0/2 for HardMode)
before applying the `Characters` filter, and the mod only clears that filter.

All other client tables, and an existing overlay identity (merged game content, another
mod's overlay), are preserved. The override lives in process memory and is re-applied on
every gateway start and `/mod_reload`; it writes nothing to `client.db`.

The reward window is `12x11` cells and gems are 1x1, so the combined choice list fits.

## Settings

`settings.json`:

```json
{
  "version": 1,
  "settings": {
    "enabled": {
      "type": "bool",
      "default": true,
      "label": "All classes' quest gems",
      "description": "Let every class choose any skill gem offered by a quest, including gems normally restricted to other classes. Turn off to restore the stock per-class filtering."
    }
  }
}
```

Set `enabled` to `false` and reload to restore the stock per-class filtering.

## Install and test

Copy `mod.json`, `settings.json` and `QuestGemsAllClasses.cs` into a folder named
`quest-gems-all-classes` under `Mods/Binaries/`, or extract a release ZIP there. Then in
game:

- `/mod` — confirm `quest-gems-all-classes` is loaded (look for the Gateway log line
  `class filter removed, sorted by gem colour`);
- open a quest reward window (for example the Act 1 gem reward) and check that gems from
  all classes are listed and grouped red, green, blue, white;
- `/mod_reload quest-gems-all-classes` — reload after editing the script or settings.

## Build and test

This mod targets LocalExile **0.9.1-beta**; the package workflow compiles against the same
release (`v0.9.1-beta`, commit `4069a1d`), see `.github/workflows/release.yml`.

For a GitHub-only build, skip to **Publish from your own repository** and use the practice
build before tagging. You do not need a local server checkout to package the mod.

To build locally, install Git, Python 3.12 and the .NET 10 SDK. If `python` is unavailable,
use `py -3` on Windows. In a terminal **inside this mod folder**, run the following once if
you do not already have the two source checkouts alongside it:

```sh
git clone --depth 1 --branch v0.9.1-beta https://github.com/LocalExile/LocalExile.git ../LocalExile
git clone https://github.com/LocalExile/Archives.git ../Archives
git -C ../Archives checkout --detach 84752afcfb8c4eda1a137a25355130846a119ae2
python -m pip install -r ../Archives/catalogue/requirements.txt
```

Run `python package.py` after each change. To use other checkout locations, run
`python package.py --server "path/to/LocalExile" --archives "path/to/Archives"`.
The script compiles against LocalExile's server libraries (`GameServer.Modding`,
`GameServer.Gateway`, and `GameServer.Core`) and runs the Archives checker on both the
folder and ZIP. Use the new files in `out/` only after the command succeeds.

## Publish from your own repository

1. Create an empty public repository on GitHub with no README, license or .gitignore.
   Clone it and copy this folder's contents into it, including `.github` and `.gitignore`.
   Keep `mod.json` at the repository root and keep the ID permanent. In the mod folder:

   ```sh
   git init -b main
   git add .
   git commit -m "feat(mod): quest gems for all classes"
   git remote add origin https://github.com/OWNER/REPO.git
   git push -u origin main
   ```

2. Add the topic `localexile-mod` to the repository so Archives discovers it.
3. Open **Actions → Check and draft mod release → Run workflow** for a practice build.
   Download the `package` artifact to inspect the ZIP and checksum. Pull requests also run
   the checks; neither creates a release.
4. Tag `quest-gems-all-classes-v1.1.0` and push the tag. The workflow compiles, verifies
   with Archives, and drafts a release with the ZIP and its SHA-256. Test the ZIP, keep its
   `.zip.sha256` companion, edit the notes with tested versions and publish a stable release.

For updates, increase the three-part version, commit, push and tag again. Never move a
published tag or replace its ZIP. To opt out, remove the topic.

[Modding API](https://github.com/LocalExile/LocalExile/blob/main/Agents/docs/dev/modding.md) ·
[Discovery rules](https://github.com/LocalExile/Archives/blob/main/catalogue/AUTHORS.md)
