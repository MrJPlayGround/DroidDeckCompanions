# Adding a companion

Start from [DroidDeck-Companion-Template](https://github.com/Droid-Deck/DroidDeck-Companion-Template), and use `companions/hollow-knight-ds` as the worked example.

## Before writing code

1. Find out how the game can be modded. A Mono Unity game takes BepInEx 5 and a small C# plugin, as here. IL2CPP Unity and other engines need a different loader.
2. Find where the game keeps what you want to show, and whether it already draws it. Hollow Knight DS renders the game's own map and icons, so nothing is redrawn by hand and no art is shipped.
3. Make a separate copy of the game to test with, and send its saves somewhere else.

## Rules that held up

- **Read only.** The mod never writes to the save, and does nothing unless `DROIDDECK_COMPANION_PORT` and `DROIDDECK_COMPANION_TOKEN` are set.
- **Show what the player has earned.** No names of items they have not found, and no position without the compass.
- **Send changes, not frames.** Compare each message with the last one sent. Send each image once per connection.
- **Resend everything on every new connection**, and when the page asks with `refresh` because it was reloaded while the link stayed open.
- **Pin downloads by SHA-256**, from the project's official release.

## The link

- DroidDeck listens on the port in `companion.json`; the mod connects and sends the token as its first line within 3 seconds.
- One JSON object per line. Lines over 1 MiB are dropped without an error, so images go in 180 KB base64 pieces.
- The link closes when the panel closes or the screen goes dark. Retry every 2 seconds.

## The page

- Plain HTML, CSS and JS for Chromium 109, touch only, about 538×405 CSS pixels in landscape on an AYN Thor.
- `node tools/bridge.js <id>` serves it on a PC with the same rules as DroidDeck.

## Checklist

1. The PC test copy runs with no errors, and `/stats` on the bridge shows 0 dropped lines and 0 bad tokens.
2. Reloading the page brings everything back.
3. Test with a new save and with everything unlocked.
4. The game starts normally without DroidDeck.
5. Try it on the handheld.
6. Raise `version` in `companion.json` and in the mod, pack it, and add the companion to the table in the README.
