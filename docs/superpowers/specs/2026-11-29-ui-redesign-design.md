# UI redesign: two designs, one layout

Status: draft, waiting for approval. Date: 2026-11-29.

## Intent

The current interface is judged plainly ugly. The redesign gives the app one layout built around time, in two looks the
user can switch between: **Modern** (default) and **Retro**. Both look like Facebook of their time, since this is an
archive of chats from 2010 onwards.

## Goals

- One layout, "C, time capsule": chats grouped under the year they were last active, a transcript in the middle, a
  month-by-month activity rail on the right in place of the timeline bar and the date field.
- Two looks, selectable in the settings dialog next to light/dark and language:
  - **Modern (C1):** Facebook blue sidebar (#3b5998), rounded shapes, ring avatars, your own messages in a soft
    bubble, system font.
  - **Retro (C3):** A's look: Lucida Grande / Tahoma at small sizes, blue bar on the sidebar, gray year bars, square
    tile avatars, flat messages with thin separators, sharp corners.
- The switcher shows a short preview graphic of each look (a small drawn miniature of the layout, not a screenshot of
  real data).
- Both looks work in light and dark mode, and in narrow windows.
- No accent stripes on one side of a box. Groups are marked by their paired avatar and a short "N people" note only.
- Spacing comes from a small set of values (4, 8, 12, 16, 24 px). The avatar column is exactly as wide as the avatar;
  the gap to the text is one value everywhere. Your own messages start their text where everyone else's do.
- The year headings in the sidebar carry no extra label (no "zuletzt aktiv").

## Non-goals and anti-goals

- No third look, no user-defined colors.
- Retro does not pretend to be exact: it is drawn from memory, with no Facebook marks or logo.
- No change to what is shown, searched or stored; this is presentation and navigation only.
- No new network access, fonts or images from outside: Retro uses fonts the system has and falls back to a plain
  sans-serif.

## Constraints

- Privacy rules stay: screenshots and previews use invented people only.
- Settings are stored server-side in `settings.json` (the port changes on every start), as a new `design` value
  (`modern` default, `retro`), validated like the other preferences.
- Both looks come from the same markup; the design is an attribute on the page and CSS variables, so features are not
  built twice. Avatars are drawn by two functions fed by the same hash of the person's name, so a person keeps a
  stable look in each design.

## Approaches considered

1. **A, B or C alone** (see [the three directions](../../design/ui-directions/README.md)): C chosen; A is kept as the
   Retro look, B stays a road not taken.
2. **Separate front ends per design:** double the work and drift. Rejected.
3. **One layout, two themes (chosen):** costs four combinations to check (two looks times light/dark), and every later
   UI change has to be checked in all of them.

## Decided by the user

- Layout C; C1 for Modern, C3 for Retro; a switcher with a preview graphic; "zuletzt aktiv" removed.

## My calls (to check)

- Modern is the default.
- The preview graphics are small inline drawings, so they follow light/dark.
- Avatar variety is improved in the same round: modern rings vary in shape (open, split, off-centre), because some
  people looked almost identical.
- Dark variants: Modern keeps the blue sidebar with a dark page; Retro gets a dark gray page with the same blue bar.

## Left to the builder

- Exact color values for the dark variants, as long as text contrast is at least 4.5:1.
- Narrow-window behaviour: the month rail hides, the sidebar becomes its own screen as it does now.
- Search, setup guide and report screens take the same variables; no separate redesign.

## Open: the capsule kit

Proposed earlier, not yet decided: drop the offline-package part of the kit (about 950 of 960 MB) and keep builds plus
source, or drop the kit entirely since the source will be on GitHub. Handled separately from this design.
