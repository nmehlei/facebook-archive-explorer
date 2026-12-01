#!/usr/bin/env bash
# Tests ci/check-release-version.sh in a throw-away repository.
set -euo pipefail
script="$(cd "$(dirname "$0")" && pwd)/check-release-version.sh"
repo=$(mktemp -d)
trap 'rm -rf "$repo"' EXIT
cd "$repo"
git init -q
commit() { git -c user.name=test -c user.email=test@example.invalid commit -q --allow-empty -m "$1"; git rev-parse HEAD; }

first=$(commit first)
git -c user.name=test -c user.email=test@example.invalid tag -a v0.1.0 -m v0.1.0
git tag v0.0.9
second=$(commit second)

failures=0
expect() { # <exit code> <description> <arguments…>
  local want=$1 what=$2 got=0
  shift 2
  bash "$script" "$@" > /dev/null 2>&1 || got=$?
  if [ "$got" != "$want" ]; then echo "FAIL: $what (exit $got, expected $want)" >&2; failures=1; fi
}

expect 0 "a new number is free" 0.1.1 "$second"
expect 0 "the same commit may be released again" 0.1.0 "$first"
expect 1 "a number released from another commit is refused" 0.1.0 "$second"
expect 1 "a lightweight tag counts too, as the release action creates" 0.0.9 "$second"
expect 2 "an empty number is refused" "" "$second"
GIT_DIR="$repo/nowhere" expect 2 "without a repository nothing is called free" 0.1.1 "$second"

[ "$failures" = 0 ] && echo "release version guard works"
exit "$failures"
