# Contributing

Thanks for helping. This program reads people's private chats, so one rule comes before everything else:

**Never put real Facebook data in an issue, a pull request, a test or a screenshot.** No downloads, no capsules, no
names, no message text. Use the invented data from `src/DemoArchive`. If a real download behaves differently, run
`facebook-archive-explorer shape <zip> --out shape.txt`, read the result and share only that: it lists field names
and counts, never values.

## Working on it

```sh
dotnet test facebook-archive-explorer.slnx -p:SkipWeb=true   # backend; -p:SkipWeb=true skips building the page
npm ci --prefix src/web && npm test --prefix src/web         # page, lint with `npm run lint`, types with `npm run typecheck`
ci/check-no-private-data.sh                                  # fails when something that looks like real data is tracked
```

The browser tests are described in the README ("Building").

- Write the test first and see it fail. Bug fixes come with a test that reproduces the bug.
- Keep the program read-only towards the user's downloads, offline (no network calls, no outside fonts or scripts) and
  free of tracking.
- New texts exist in every language: English in `src/web/lib/i18n.ts`, the others in `src/web/lib/locales/` (a test checks that none is missing).
- Both looks (Modern, Retro) in light and dark must stay readable; use the CSS tokens, not fixed colours.
- Changes go through a pull request. Commit messages: `feat:`, `fix:`, `docs:`, `refactor:`, `test:`.
- Versions come from GitVersion in mainline mode: each merge to `main` is a new patch version and is released
  (merges of routine dependency updates, and any change whose title starts with `chore(deps`, are not released on
  their own; start the Release workflow by hand if one must be). Version numbers of releases can therefore skip.
  Put `+semver: minor` or `+semver: major` in a commit message to raise the number.

## Reporting a problem

Use the issue templates. For a security problem, see [SECURITY.md](SECURITY.md) instead.
