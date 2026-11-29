#!/usr/bin/env bash
# Builds the app from this kit without the internet.  ./rebuild.sh <rid> [output folder]
#   rid: osx-arm64 | osx-x64 | win-x64 | linux-x64 | linux-arm64
set -euo pipefail
[ $# -ge 1 ] || { echo "usage: $0 <rid> [output folder]" >&2; exit 2; }
kit=$(cd "$(dirname "$0")" && pwd)
mkdir -p "${2:-$PWD/rebuilt-$1}"
out=$(cd "${2:-$PWD/rebuilt-$1}" && pwd)

# everything happens in a temporary copy, so the kit stays as it is
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cp -R "$kit/source" "$work/source"
cp -R "$kit/npm-cache" "$work/npm-cache"

export NEXT_TELEMETRY_DISABLED=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_USE_MSBUILD_SERVER=0
export NUGET_PACKAGES="$work/packages"

# npm finds cached packages by their address, so it must be the one they came from; offline, it is never contacted
(cd "$work/source/src/web" && npm ci --offline --no-audit --no-fund --cache "$work/npm-cache" --registry=https://registry.npmjs.org/)
dotnet publish "$work/source/src/Explorer" -c Release -r "$1" -o "$out" \
  -p:RestoreSources="$kit/nuget" -p:UseSharedCompilation=false -nodeReuse:false
echo "built: $out"
