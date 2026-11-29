#!/usr/bin/env bash
# Proves that a capsule kit builds with nothing but the kit and the two tools: empty home folder (so no package
# caches), unusable proxy and registry. Run it inside a network sandbox to rule out the network altogether:
#   Linux:  sudo unshare --net -- sudo -u "$USER" env PATH="$PATH" ci/verify-kit.sh <kit.zip> <rid>
#   macOS:  sandbox-exec -p '(version 1)(allow default)(deny network-outbound (remote ip))' ci/verify-kit.sh <kit.zip> <rid>
set -euo pipefail
[ $# -eq 2 ] || { echo "usage: $0 <kit.zip> <rid>" >&2; exit 2; }
zip=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$work/home" "$work/kit"
unzip -q "$zip" -d "$work/kit"
env HOME="$work/home" DOTNET_CLI_HOME="$work/home" \
  HTTP_PROXY=http://127.0.0.1:9 HTTPS_PROXY=http://127.0.0.1:9 http_proxy=http://127.0.0.1:9 https_proxy=http://127.0.0.1:9 \
  npm_config_registry=http://127.0.0.1:9/ \
  bash "$work/kit/rebuild.sh" "$2" "$work/out"
program="$work/out/facebook-archive-explorer"
[ -f "$program" ] || program="$program.exe"
[ -f "$program" ] || { echo "no program was built" >&2; exit 1; }
echo "the kit builds offline"
