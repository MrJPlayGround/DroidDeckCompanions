# DroidDeckCompanions

Second-screen companions for PC games running in DroidDeck on dual-screen handhelds. Each one works with your own copy of the game.

| Companion | Game | Version | Shows |
| --- | --- | --- | --- |
| [Hollow Knight DS](companions/hollow-knight-ds/package/README.md) | Hollow Knight (Steam, 1.5.12620) | 0.2.0 | Live map, charms, inventory, masks, soul and geo |

## Layout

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
