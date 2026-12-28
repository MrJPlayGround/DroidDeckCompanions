# Usage: bash tools/pack.sh <companion id>   Zips its package/ into dist/. Build the mod first.
# Windows' own tar writes the forward slashes DroidDeck needs.
root=$(cd "$(dirname "$0")/.." && pwd); id=${1:?companion id}; mkdir -p "$root/dist"; cd "$root/companions/$id/package" || exit 1
for f in $(node -p "JSON.parse(require('fs').readFileSync('companion.json')).install.files.map(f=>f.from).join(' ')"); do
  [ -n "$(find "$f" -type f 2>/dev/null)" ] || { echo "missing $f: build the mod first"; exit 1; }
done
v=$(node -p "JSON.parse(require('fs').readFileSync('companion.json')).version"); out="$root/dist/${id%-ds}-companion-$v.ddcompanion"
rm -f "$out" "$root/dist/tmp.zip"
/c/Windows/System32/tar.exe -a -cf ../../../dist/tmp.zip $(find . -type f | sed "s,^\./,,") && mv "$root/dist/tmp.zip" "$out" && sha256sum "$out"
