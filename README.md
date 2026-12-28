# DroidDeckCompanions

Second-screen companions for PC games running in DroidDeck on dual-screen handhelds. Each one works with your own copy of the game.

## Companions

| | Companion | Game | Download |
| --- | --- | --- | --- |
| <img src="companions/hollow-knight-ds/screenshots/charms.jpg" width="360"> | **[Hollow Knight DS](companions/hollow-knight-ds/package/README.md)**<br>Live map, charms and inventory, with masks, soul and geo always in view. | Hollow Knight on Steam, 1.5.12620 | **[0.2.0](https://github.com/MrJPlayGround/DroidDeckCompanions/releases/download/hollow-knight-ds-v0.2.0/hollow-knight-ds-0.2.0.ddcompanion)**<br>[Release notes](https://github.com/MrJPlayGround/DroidDeckCompanions/releases/tag/hollow-knight-ds-v0.2.0) |
| <img src="companions/silksong-ds/screenshots/tools.jpg" width="360"> | **[Silksong DS](companions/silksong-ds/package/README.md)**<br>Live map, tools and crests, tasks, inventory and journal, with health, silk and rosaries always in view. | Hollow Knight: Silksong on Steam, 1.1.33502 | **[0.2.0](https://github.com/MrJPlayGround/DroidDeckCompanions/releases/download/silksong-ds-v0.2.0/silksong-ds-0.2.0.ddcompanion)**<br>[Release notes](https://github.com/MrJPlayGround/DroidDeckCompanions/releases/tag/silksong-ds-v0.2.0) |

Everything on the second screen is drawn by your own copy of the game.

### Hollow Knight DS

| Map | Charms | Inventory |
| --- | --- | --- |
| ![The live map on an AYN Thor](companions/hollow-knight-ds/screenshots/map.png) | ![The charms tab](companions/hollow-knight-ds/screenshots/charms.jpg) | ![The inventory tab](companions/hollow-knight-ds/screenshots/inventory.jpg) |

### Silksong DS

| Map | Tools | Tasks | Inventory |
| --- | --- | --- | --- |
| ![The live map](companions/silksong-ds/screenshots/map.jpg) | ![The tools tab](companions/silksong-ds/screenshots/tools.jpg) | ![The tasks tab](companions/silksong-ds/screenshots/tasks.jpg) | ![The inventory tab](companions/silksong-ds/screenshots/inventory.jpg) |

The tools, tasks and inventory pictures show a small early-game sample, to keep them free of spoilers.

## Install

1. Download the `.ddcompanion` file for your game from the table above or from [Releases](https://github.com/MrJPlayGround/DroidDeckCompanions/releases).
2. Import it in DroidDeck.
3. Start the game from DroidDeck and open the companion on the second screen.

Something wrong? [Open an issue](https://github.com/MrJPlayGround/DroidDeckCompanions/issues) with your device, the game version, and `BepInEx/LogOutput.log` from the game folder.

## Repository layout

- `companions/<id>/package/`: what goes in the `.ddcompanion` file: `companion.json`, the page and the mod
- `companions/<id>/src/`: the mod's source
- `companions/<id>/dev/`: tools for testing that game on a PC
- `tools/bridge.js`: stands in for DroidDeck on a PC
- `tools/pack.sh`: makes the `.ddcompanion` file
- [docs/porting.md](docs/porting.md): how to add the next game

## Build

On Windows with Git Bash and Node. The steps are the same for each game:

1. Make a separate copy of your game to build and test with: for Hollow Knight, `companions/hollow-knight-ds/dev/new-test-copy.ps1` does it. For Silksong, copy the game folder, add BepInEx, and run `companions/silksong-ds/dev/isolate-test-copy.ps1` on the copy. Turn off Steam Cloud for the game first: Steam syncs your real saves when a copy runs too. Set `HKDS_TEST_COPY` or `SKDS_TEST_COPY` to its folder.
2. `companions/<id>/build.ps1` compiles the mod.
3. `bash tools/pack.sh <id>` writes the package to `dist/`.

This repository contains no game files. Not affiliated with DroidDeck or the games' makers.
