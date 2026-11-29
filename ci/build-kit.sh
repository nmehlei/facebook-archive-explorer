#!/usr/bin/env bash
# Builds the capsule kit: source (the committed HEAD), copies of every NuGet and npm dependency for all platforms,
# ready-made builds and rebuild instructions. Needs the network; rebuilding from the kit does not.
#   ci/build-kit.sh <version> <folder with builds/<rid>/ subfolders> <output folder>
set -euo pipefail
[ $# -eq 3 ] || { echo "usage: $0 <version> <builds folder> <output folder>" >&2; exit 2; }
version=$1
builds=$(cd "$2" && pwd)
mkdir -p "$3"
out=$(cd "$3" && pwd)
root=$(cd "$(dirname "$0")/.." && pwd)
rids="osx-arm64 osx-x64 win-x64 linux-x64 linux-arm64"
name="facebook-archive-explorer-$version-capsule-kit"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
kit="$work/kit"
mkdir -p "$kit/source" "$kit/nuget" "$kit/builds"

git -C "$root" archive HEAD | tar -x -C "$kit/source"

echo "== NuGet packages for: $rids"
cp -R "$kit/source" "$work/restore"
for rid in $rids; do
  NUGET_PACKAGES="$work/packages" dotnet publish "$work/restore/src/Explorer" -c Release -r "$rid" \
    -p:SkipWeb=true -o "$work/restore-out/$rid" >"$work/restore-$rid.log" 2>&1 || { tail -30 "$work/restore-$rid.log" >&2; exit 1; }
done
find "$work/packages" -name '*.nupkg' -exec cp {} "$kit/nuget/" \;

echo "== npm packages (every platform)"
# a real install first: besides the packages, npm looks up package descriptions, and only an install caches those
rm -rf "$work/restore/src/web/node_modules"
(cd "$work/restore/src/web" && npm ci --no-audit --no-fund --ignore-scripts --cache "$kit/npm-cache" >"$work/npm-ci.log" 2>&1) \
  || { tail -30 "$work/npm-ci.log" >&2; exit 1; }
# then what the install skipped: the packages for the other platforms
node -e '
  const lock = require(process.argv[1]);
  const urls = Object.values(lock.packages).map((p) => p.resolved).filter((u) => u && u.startsWith("https://"));
  console.log([...new Set(urls)].join("\n"));
' "$kit/source/src/web/package-lock.json" > "$work/urls"
xargs -n 20 npm cache add --cache "$kit/npm-cache" < "$work/urls" >/dev/null
rm -rf "$kit/npm-cache/_logs"

found=0
for rid in $rids; do
  if [ -d "$builds/$rid" ]; then
    cp -R "$builds/$rid" "$kit/builds/$rid"
    found=$((found + 1))
  else
    echo "note: no build for $rid"
  fi
done
[ "$found" -gt 0 ] || { echo "no builds found in $builds" >&2; exit 1; }

cp "$root/ci/kit/rebuild.sh" "$kit/rebuild.sh"
sed -e "s/@VERSION@/$version/g" -e "s/@DOTNET@/$(dotnet --version)/g" -e "s/@NODE@/$(node --version)/g" -e "s/@NPM@/$(npm --version)/g" \
  "$root/ci/kit/REBUILD.md" > "$kit/REBUILD.md"
cp "$root/LICENSE" "$kit/LICENSE"

rm -f "$out/$name.zip"
(cd "$kit" && zip -qr "$out/$name.zip" .)
echo "written: $out/$name.zip ($(du -h "$out/$name.zip" | cut -f1))"
