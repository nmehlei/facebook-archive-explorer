# UI redesign Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One time-based layout in two switchable looks, Modern and Retro, each in light and dark.

**Architecture:** The look is an attribute on `<html>` (`data-design="modern|retro"`); colors, fonts, radii and spacing are CSS variables defined per attribute, so markup is shared. Avatars are drawn by two functions fed by the same hash. The preference is stored server-side like theme and language.

**Tech Stack:** .NET 10 (preferences), Next.js 16 static export, React 19, vitest, Playwright e2e on invented data.

**Spec:** `docs/superpowers/specs/2026-11-29-ui-redesign-design.md`. Mockup: `docs/design/ui-directions/c1-c3.html` (C1 = Modern, C3 = Retro).

## Global Constraints

- System fonts only, nothing loaded from the internet. Retro font stack: `"Lucida Grande", Tahoma, Verdana, sans-serif`.
- No accent stripe on one side of any box. Groups: paired avatar plus "N people" note.
- Spacing only from 4, 8, 12, 16, 24 px (`--s1`…`--s5`). Avatar column width equals the avatar width; the gap to text is one token (`--gap`); your own messages start their text where everyone else's do.
- No "zuletzt aktiv"/"last active" label on year headings.
- Text contrast at least 4.5:1 in all four combinations (modern/retro × light/dark).
- Privacy: previews, screenshots and tests use invented people only. Never open the real export or capsule.
- All new texts exist in English and German (`src/web/lib/i18n.ts`).
- Existing behaviour stays: search, gallery, jump to month, loading older messages, notices, emoji, reactions, sender colours in groups.
- Test commands: `npm --prefix src/web test`, `npm --prefix src/web run lint`, `npm --prefix src/web run typecheck`; backend `dotnet test -p:SkipWeb=true`; browser `EXPLORER_BIN=<published binary> npm run e2e --prefix src/web` in a throw-away home.

## Review Focus

- A very long chat title or sender name: truncates with an ellipsis, never pushes the layout.
- A chat with no messages date (`lastMs` null): listed, under a heading that is not a year.
- 300+ chats: grouping and rendering stay instant.
- Emoji-only messages and wide pictures inside the new transcript: no overflow, still large.
- Window of 375 px: sidebar and chat are separate screens, the month rail is hidden, nothing scrolls sideways.

## Task 1: Design preference (backend)

**Files:** Modify `src/Explorer/Web/Settings.cs`; test in the existing preferences test (find with `grep -rn Preferences tests/Explorer.Tests`).

**Interfaces:** Produces `Preferences(Theme, Language, Dates, Design = "modern")`; JSON field `design`.

- [ ] Test: `Design` defaults to `"modern"`; `"retro"` round-trips through PUT/GET `/api/preferences`; `"neon"` is rejected (400) and not stored; a settings file written before this change (no `design`) reads as modern.
- [ ] Run `dotnet test -p:SkipWeb=true` and see the tests fail.
- [ ] Add `string Design = "modern"` to the record; `Valid` also requires `Design is "modern" or "retro"`.
- [ ] Run again: pass. Commit `feat: design preference`.

## Task 2: Tokens and the design attribute

**Files:** Modify `src/web/lib/types.ts` (`Preferences.design: "modern" | "retro"`), `src/web/app/page.tsx` (DEFAULTS, effect setting `document.documentElement.dataset.design`), `src/web/app/globals.css`; create `src/web/lib/design.ts`, test `src/web/lib/design.test.ts`.

**Interfaces:** Produces `type Design = "modern" | "retro"`; `DesignContext` and `useDesign(): Design` in `lib/design.ts`; CSS tokens on `[data-design="modern"]` and `[data-design="retro"]` (not on `:root`, so a preview element can carry its own attribute): `--bg --panel --side --side-ink --side-muted --side-select --side-select-ink --year-ink --border --text --muted --accent --name --mine --bar --bar-on --radius --font --font-size --gap --s1…--s5` and the existing ones (`--done`, `--warn-*`, `--bad-*`, `--group*`). Each colour is `light-dark(…)`; values from the mockup (Modern: sidebar #3b5998, accent #0866ff; Retro: sidebar header #3b5998, list #f7f7f7, year bar #e9ebee, selection #d8dfea). Dark: Modern keeps the blue sidebar (darkened) on #18191a; Retro dark gray page with the same blue bar.

- [ ] Test: `useDesign()` returns the provided design, `"modern"` without a provider.
- [ ] Implement the context, the preference default and the effect; replace the `:root` palette by the two attribute blocks, `<html>` gets `data-design="modern"` by default in `layout.tsx` so the first paint has tokens.
- [ ] `typecheck`, `lint`, `test` pass; commit `feat: design tokens and attribute`.

## Task 3: Chats grouped by year

**Files:** Create `src/web/lib/years.ts`, test `src/web/lib/years.test.ts`.

**Interfaces:** Produces `groupByYear(chats: ChatSummary[]): { year: number | null; chats: ChatSummary[] }[]` — newest year first, chats keep their incoming order inside a year, `lastMs` null in a final group with `year: null`; year is the local calendar year.

- [ ] Test: three chats in 2018/2018/2015 → two groups in that order; a chat at 31 Dec 23:30 local belongs to that year; null last → final group; empty list → `[]`; 400 chats group in under 50 ms.
- [ ] Run, fail; implement; run, pass; commit `feat: group chats by year`.

## Task 4: Shell and sidebar

**Files:** Modify `src/web/app/page.tsx`, `src/web/components/ChatList.tsx`, `globals.css`; delete the large header for the readable state; tests `viewer.test.tsx`, `page` tests updated.

**Interfaces:** Consumes `groupByYear`. Produces: when a capsule is readable and the tab is not the guide, a two-column shell: sidebar (brand + logo + gear, small nav Chats / Search / Setup as the former tabs, chat filter, All/Private/Groups, year headings with chats) and a main area. Otherwise (setup, guide, no chats) a centred single column with the same brand row. The own picture stays in the sidebar brand row. Year headings are plain text (no label). Rows: avatar, title, one-line preview, group note "N people" (reuse `GroupBadge` as plain text, no pill in Retro). Selected row uses `--side-select`.

- [ ] Update tests first: year headings appear for invented chats; headings contain no "last active"; filter and kind tabs still work; selecting a chat still opens it.
- [ ] Implement; keep the narrow-window rule (below 760 px sidebar and chat are separate screens).
- [ ] All web checks pass; commit `feat: time-based sidebar`.

## Task 5: Chat head and month rail

**Files:** Modify `src/web/components/ChatView.tsx`; create `src/web/components/MonthRail.tsx` (replaces `Timeline.tsx`, delete it and its CSS); remove `DateField` from `ChatView` (keep the component if search still uses it; otherwise delete); test `src/web/components/monthrail.test.tsx`.

**Interfaces:** Consumes `monthsOf`, `monthStart`, `formatMonth` from `lib/timeline` / `lib/format`. Produces `MonthRail({ t, locale, days: TimelineDay[], current: string | null, onJump(ts: number): void })`: months grouped under year headings, newest first, one row per month with a bar scaled to the busiest month, the row of `current` marked; `ChatView` keeps `current` as the month last jumped to. Head: avatar, title, kind and count, chat search field on the right, gallery link. Rail hidden below 960 px.

- [ ] Test: months render under their years newest first; clicking a row calls `onJump(monthStart(month))`; the current row has `aria-current="true"`; bar widths are proportional (busiest 100 %, minimum 8 %); empty days render nothing.
- [ ] Implement, wire into `ChatView`, drop the toolbar row and date field; existing `viewer.test.tsx` expectations updated.
- [ ] Checks pass; commit `feat: chat head and month rail`.

## Task 6: Transcript layout

**Files:** Modify `src/web/components/MessageList.tsx`, `globals.css`, `viewer.test.tsx`.

**Interfaces:** Each turn (a run of messages by one person, from `rowsOf`) is a grid: avatar column (`--avatar`, 40 px Modern, 32 px Retro) + `--gap` + body. Body starts with the sender name (own messages: "You"/"Du") and the time on the same line; following messages of the run sit under it. Modern: own messages get a soft bubble (`--mine`) whose text still starts at the common text edge (bubble extends left by the bubble padding into the gap, which is at least 2×padding). Retro: no bubbles, thin separator between turns, time at the right edge. Day headings keep their rows. Notices, attachments, shares, reactions and jumbo emoji keep working inside the body.

- [ ] Update tests first: own and other turns share the same text offset (class structure: both inside `.turn .body`); sender line carries name and time; emoji-only message still gets the jumbo class; notice card renders.
- [ ] Implement; remove `.bubble`/`.avatar-slot` rules and the left stripe-like `padding-left` on groups.
- [ ] Checks pass; commit `feat: transcript layout`.

## Task 7: Two avatar styles

**Files:** Modify `src/web/lib/avatar.ts`, `src/web/components/Avatar.tsx`, `src/web/lib/avatar.test.ts`.

**Interfaces:** Produces `ringsOf(seed): RingDesign` (hue from the Facebook family: 195–260 plus slate and teal/violet neighbours; variants `solid`, `open`, `split`, `offset`; 2–3 rings; light or dark ground) and `tilesOf(seed): TileDesign` (4×4 mirrored pattern, one ground and one ink from a blue-grey set); `designOf` is removed. `Avatar` reads `useDesign()`: Modern draws rings in a rounded square, Retro tiles in a square; groups: Modern = two overlapping, Retro = 2×2 mosaic. Same seed, same picture, in every version.

- [ ] Test (fail first): both functions are deterministic; 60 invented names give at least 55 distinct designs each; no two of ten fixed sample names have the same variant+hue pair; all ring colours stay inside the allowed hue ranges.
- [ ] Implement; keep `hueOf` for sender colours.
- [ ] Checks pass; commit `feat: ring and tile avatars`.

## Task 8: Design switcher in the settings

**Files:** Modify `src/web/components/SettingsDialog.tsx`, `src/web/lib/i18n.ts`, `globals.css`, `settings.test.tsx`; create `src/web/components/DesignPreview.tsx`.

**Interfaces:** `DesignPreview({ design })` renders a 120×72 inline drawing of the layout (sidebar, rows, transcript, rail) inside an element carrying `data-design={design}`, using the tokens, so it follows light/dark. Dialog gets a fieldset "Design / Look" with two radio cards (preview + name: Modern / Retro; Modern / Retro in German too). Changing it calls `onChange({ ...preferences, design })`.

- [ ] Test: both options present with their previews; choosing Retro calls `onChange` with `design: "retro"`; the page element gets `data-design="retro"`; German labels render.
- [ ] Implement; commit `feat: design switcher with previews`.

## Task 9: Remaining screens, dark mode, narrow windows

**Files:** Modify `globals.css`; `src/web/e2e/guide.spec.ts`.

**Interfaces:** Guide, report, search, file picker, settings (and the since-removed kit card) use only tokens (no hard-coded colours; grep `#` and `rgba(` in `globals.css` outside the token blocks and fix). Search results and gallery follow the transcript spacing tokens.

- [ ] e2e on invented data: for each of the four combinations (set through settings) screenshot the chat view at 1440×900 and the guide at 375×800 into `test-results/`; assert no horizontal overflow at 375 px (`scrollWidth <= clientWidth`); assert text/background contrast ≥ 4.5 for body text, sidebar text, year heading and selected row, read from computed styles.
- [ ] Look at the screenshots; fix spacing or contrast problems found; commit `feat: all screens on the tokens, dark mode and narrow windows`.

## Task 10: Showcase and docs

**Files:** `docs/screenshots/` (generated from the invented data only), `README.md`, `docs/design/ui-directions/README.md`, the spec header.

- [ ] Add screenshots of both designs (light) to `docs/screenshots/`; README gets a short "Looks" paragraph; spec status becomes "approved"; ui-directions README notes C1/C3 shipped, A as Retro, B not taken.
- [ ] `ci/check-no-private-data.sh`, full web + .NET tests, publish `osx-x64`, run e2e; commit `docs: screenshots of both designs`.
