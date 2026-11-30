#!/usr/bin/env bash
# Fails when files that look like real Facebook data are tracked: downloads, capsules, databases, media.
# Pictures are only allowed under docs/screenshots/ and docs/brand/ (generated, never real).
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

bad=$(git ls-files | grep -E -i \
  -e '\.(zip|7z|db|sqlite|sqlite3|jpe?g|png|gif|webp|heic|mp4|mov|webm|m4a|aac|ogg|opus|mp3|wav)$' \
  -e '(^|/)message_[0-9]+\.(json|html)$' \
  -e '(^|/)your_facebook_activity/' \
  -e '(^|/)originals/' \
  -e '(^|/)(capsule\.json|checksums\.sha256)$' \
  | grep -v -E '^docs/(screenshots|brand)/' || true)

if [ -n "$bad" ]; then
  echo "These tracked files look like private data — never commit real downloads or capsules:" >&2
  echo "$bad" >&2
  exit 1
fi
echo "no private-looking data tracked"
