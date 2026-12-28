# Building the companions

To just download and install them, see the [front page](../README.md).

- `companions/<id>/`: `src/` is the mod, `package/` is what goes in the `.ddcompanion` file, `dev/` is for testing on a PC
- `tools/`: `pack.sh` makes the `.ddcompanion` file, `bridge.js` stands in for DroidDeck on a PC
- [porting.md](porting.md): how to add the next game

## Build

You need Windows, Git Bash and Node.

1. Turn off Steam Cloud for the game: Steam syncs your real saves when a copy runs too.
2. Make a separate copy of the game with BepInEx, and point `HKDS_TEST_COPY` or `SKDS_TEST_COPY` at it.
   - Hollow Knight: `companions/hollow-knight-ds/dev/new-test-copy.ps1` does it all.
   - Silksong: copy the game folder, add BepInEx, then run `companions/silksong-ds/dev/isolate-test-copy.ps1` on the copy.
3. Run `companions/<id>/build.ps1`, then `bash tools/pack.sh <id>`. The package lands in `dist/`.

## Release

Companions are called "Game - Companion - version". The `-ds` in the two folder names is their id in DroidDeck: changing it would make an update install as a second companion.

1. Raise `version` in `companion.json` and in the mod, build, pack, and push.
2. `gh release create <game>-companion-v<version> dist/<game>-companion-<version>.ddcompanion --title "<Game> - Companion - <version>" --notes-file <notes>`
3. Update the version, game version and links in the README table. Screenshots go in `docs/screenshots/<id>/`.
