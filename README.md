# DroidDeckCompanions: source

The code behind the companions. To download and install them, go to the [front page](https://github.com/MrJPlayGround/DroidDeckCompanions).

- `companions/<id>/`: `src/` is the mod, `package/` is what goes in the `.ddcompanion` file, `dev/` is for testing on a PC
- `tools/`: `pack.sh` makes the `.ddcompanion` file, `bridge.js` stands in for DroidDeck on a PC
- [docs/porting.md](docs/porting.md): how to add the next game

## Build

You need Windows, Git Bash and Node.

1. Turn off Steam Cloud for the game: Steam syncs your real saves when a copy runs too.
2. Make a separate copy of the game with BepInEx, and point `HKDS_TEST_COPY` or `SKDS_TEST_COPY` at it.
   - Hollow Knight: `companions/hollow-knight-ds/dev/new-test-copy.ps1` does it all.
   - Silksong: copy the game folder, add BepInEx, then run `companions/silksong-ds/dev/isolate-test-copy.ps1` on the copy.
3. Run `companions/<id>/build.ps1`, then `bash tools/pack.sh <id>`. The package lands in `dist/`.

## Release

Companions are called "Game - Companion - version". The `-ds` in the two folder names is their id in DroidDeck: changing it would make an update install as a second companion.

1. Raise `version` in `companion.json` and in the mod, build, pack, and push this branch.
2. `gh release create <game>-companion-v<version> dist/<game>-companion-<version>.ddcompanion --target source --title "<Game> - Companion - <version>" --notes-file <notes>`
3. On `main`, update the version, game version and links in the README table. Screenshots go in `screenshots/<id>/`.

`main` holds only the front page, so never merge the two branches.

Contains no game files. Not affiliated with DroidDeck or the games' makers.
