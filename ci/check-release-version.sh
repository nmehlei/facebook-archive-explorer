#!/usr/bin/env bash
# Fails when a release v<version> would replace one made from another commit: the release action would
# silently overwrite its downloads. Usage: check-release-version.sh <version> <commit>, in a clone with tags.
set -euo pipefail
version=${1:-}
commit=${2:-}
if [ -z "$version" ] || [ -z "$commit" ]; then
  echo "usage: $0 <version> <commit>" >&2
  exit 2
fi

if ! git rev-parse --git-dir > /dev/null 2>&1; then
  echo "not in a git repository, cannot tell whether v$version was released" >&2
  exit 2
fi

tagged=$(git rev-parse -q --verify "refs/tags/v$version^{commit}" || true)
if [ -n "$tagged" ] && [ "$tagged" != "$commit" ]; then
  echo "v$version was already released from $tagged; this run builds $commit." >&2
  echo "The version did not move on — check GitVersion.yml, and commit messages for +semver: none or skip." >&2
  exit 1
fi
echo "v$version is free for $commit"
