# DroidDeckCompanions

Second-screen companions for PC games running in DroidDeck on dual-screen handhelds. Each one works with your own copy of the game.

## Companions

### Hollow Knight DS

The live map, your charms and your inventory on the bottom screen, with masks, soul and geo always in view. Everything is drawn by your own copy of the game.

**[Download 0.2.0](https://github.com/MrJPlayGround/DroidDeckCompanions/releases/tag/hollow-knight-ds-v0.2.0)** · [Details](companions/hollow-knight-ds/package/README.md) · Hollow Knight on Steam, version 1.5.12620 · tested on an AYN Thor Max

| Map | Charms | Inventory |
| --- | --- | --- |
| ![The live map on an AYN Thor](companions/hollow-knight-ds/screenshots/map.png) | ![The charms tab](companions/hollow-knight-ds/screenshots/charms.jpg) | ![The inventory tab](companions/hollow-knight-ds/screenshots/inventory.jpg) |

### In progress: Silksong DS

A live map and more for Hollow Knight: Silksong. With health and silk, tools and crests, tasks, inventory and journal. Tested on a PC, not yet played through on a handheld, so there is no release yet. [Source](companions/silksong-ds)

## Install

1. Download the `.ddcompanion` file from [Releases](https://github.com/MrJPlayGround/DroidDeckCompanions/releases).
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

## Build Hollow Knight DS

On Windows with Git Bash and Node:

1. `companions/hollow-knight-ds/dev/new-test-copy.ps1` makes a separate copy of your game to build and test with. Set `HKDS_TEST_COPY` to its folder.
2. `companions/hollow-knight-ds/build.ps1` compiles the mod.
3. `bash tools/pack.sh hollow-knight-ds` writes the package to `dist/`.

This repository contains no game files. Not affiliated with DroidDeck or the games' makers.
