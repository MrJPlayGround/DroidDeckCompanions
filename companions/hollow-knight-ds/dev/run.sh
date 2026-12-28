# Rebuilds the mod and restarts the test copy; tools/bridge.js stands in for DroidDeck. Orders for the test driver go in
# orders.txt in the test copy. The game shares its display settings with your real install: export
# "HKCU\Software\Team Cherry\Hollow Knight" with reg.exe first, and import it again when you are done.
G=$(cygpath "${HKDS_TEST_COPY:?set it to the test copy folder}"); here=$(cd "$(dirname "$0")/.." && pwd)
echo quit > "$G/orders.txt"; for i in $(seq 1 12); do tasklist | grep -q hollow_knight.exe || break; sleep 1; done; rm -f "$G/orders.txt"
powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$here/build.ps1")" -Test || exit 1
rm -f "$G/BepInEx/LogOutput.log"
cd "$G" && DROIDDECK_COMPANION_PORT=27367 DROIDDECK_COMPANION_TOKEN=dev-token exec ./hollow_knight.exe -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile "$(cygpath -m "$G")/player.log"
