# Facebook Archive Explorer — design

Date: 2026-11-26 · Status: waiting for approval

Items marked **(call)** were decided while writing and have not been discussed yet.

## Intent

A time capsule of old Facebook chats. They must stay readable in about 10 years, even if people have left
Facebook, the account is lost, or Meta changes or drops its export. Assumption: we can keep our own app
working; nothing external can be relied on.

The app is the counterpart of [whatsapp-archive-explorer](https://github.com/nmehlei/whatsapp-archive-explorer):
one self-contained executable (.NET + embedded Next.js UI), fully local, SQLite FTS search, timeline.

It does three jobs:

1. **Guide** the user through getting their data from Meta.
2. **Save** that data into a capsule that depends on nothing external.
3. **Explore** the chats in it.

## Goals

- A guided path from "I have nothing yet" to "my capsule is complete and copied".
- A self-describing capsule that keeps everything downloaded, including data the app cannot read yet.
- Merge several downloads (regular, end-to-end encrypted, later ones) without ever losing a message.
- Chats first: text and everything sent in them, with search and a timeline.
- An honest report of what is in the capsule and what is missing.

## Non-goals (for now)

- Views for posts, albums, comments and friends. Their raw data is still kept in the capsule.
- A shared WhatsApp + Messenger app. The Facebook reading code stays separate from the UI and the data model is
  documented, so merging later stays possible, though it would take real work.
- Exporting as plain web pages (rejected).
- Signing in to Facebook, scraping, or automating Meta's pages.
- Built-in encryption: a lost password or outdated tool could lock the user out.
- Editing or deleting chats; Instagram; mobile apps.

## Anti-goals (this would be a failure)

- Data silently lost: skipped, merged away or dropped without being counted.
- A capsule that needs Meta, the network or the account to be read.
- Real names or message text in the repo, in terminal output, in reports or in screenshots.

## Constraints

- No network requests by the app. No telemetry (this overrides the usual OpenTelemetry preference).
- Meta's downloads are never modified, moved or deleted. The app writes only to the capsule, its cache and its
  settings folder.
- The real export is not available yet, and the format is only partly documented.
- Development, including by AI agents, never opens the real export or capsule. The only inputs from real data
  are counts and the shape report (below), which the user runs and shares.
- Layout: `src/`, `tests/`, `ci/`, `docs/`.

## Approaches

| Approach | Trade-off | Result |
|---|---|---|
| Separate app, starting from copies of the WhatsApp app's generic parts | Some fixes done twice; no combined search | **Chosen**: fits Facebook data, no risk to the released WhatsApp app while the format is uncertain |
| One shared chat archive app | One capsule and one search, but reworks a working app, with compatibility risk | Not now |
| Converter into the WhatsApp app's input format | Least work, but loses Messenger details, and posts never fit | Rejected |

For durability: a plain web page export was proposed and **rejected**. The chosen answer is a versioned capsule
that our app reads. Collecting data from Facebook with our own tool was rejected: it depends on exactly what
cannot be trusted.

## The capsule

The capsule is the app's library. Importing writes into it; the app reads only from it **(call)**.

```
facebook-capsule/
  capsule.json        format version, capsule id, list of imports
  FORMAT.md           how to read everything without our code
  originals/<import>/ Meta's downloads, copied byte for byte
  data/               chats as versioned JSON, UTF-8 with the encoding repaired
  media/              attachments, named by SHA-256 (identical files stored once)
  checksums.sha256    every file above, plus app/
  app/                optional: source, dependency copies, builds
```

- `originals/` is the source of truth. `data/` and `media/` can be rebuilt from it, so a better importer in a
  later version fixes earlier mistakes. The app offers this as "Re-read originals" and does it into a staging
  folder that replaces the old data only on success.
- Everything in a download is kept in `originals/`, including unknown or unreadable files.
- Cost: media is stored about twice. The app shows the space needed and checks free space before importing.
- The search index stays in the user cache folder and can always be rebuilt.
- An import is atomic: an interrupted one leaves the capsule as it was. A lock stops two instances writing.
- A newer app reads every older capsule format. An older app refuses to write to a newer one. No import ever
  changes a file in `originals/`.

### Export a copy

"Export capsule" writes a complete copy to a folder the user picks (for the second disk), then verifies it
against the checksums **(call: this is the export action; day-to-day imports need no separate export step)**.
"Check capsule" verifies checksums at any time and reports damaged, missing and unexpected files by count and
capsule path.

### The app inside the capsule

- Each release also publishes a **capsule kit**: source, NuGet and npm dependency copies for all supported
  platforms, builds for macOS (arm64, x64), Windows x64 and Linux (x64, arm64), and rebuild instructions.
- The running app cannot download it. The user downloads the kit and adds it through the app, which checks it
  against the release's SHA-256 list and puts it in `app/` **(call)**.
- Release CI proves that the kit builds with the network disabled. Build tools (.NET SDK, Node.js) are not
  included. Their versions are written down.
- Remaining risk: old builds may stop running and matching build tools may become hard to get.

## Getting the data in

### Guide

Opens automatically for an empty capsule and stays reachable later. It is a checklist with its progress saved
in the capsule:

1. **Request the regular download.** Accounts Center → Your information and permissions → Export your
   information → Create export. Settings: **JSON**, **All time**, **highest media quality**, and **all
   categories**, so posts and photos are already in the capsule when the app learns to show them.
2. **Request the end-to-end encrypted chats** separately (Messenger → Privacy & safety → End-to-end encrypted
   chats → Message storage → download; reportedly on a computer only).
3. **Save the files when ready.** The finished export reportedly stays available for four days. Download every
   part.
4. **Add them to the capsule.**
5. **Check the report.**
6. **Make a second copy** on another encrypted disk, and keep the recovery keys safe.

Rules:

- The guide only shows instructions and links. A link opens Meta's page in the browser when clicked; the app
  itself sends nothing and never asks for Facebook credentials.
- Meta moves its menus. Each step says when it was last checked, describes the goal as well as the clicks, and
  stays "not yet verified" until someone has done it on the live site. None is verified today.
- Steps that import can prove (which download kinds are present, JSON or HTML) tick themselves; the others
  are ticked by hand. An HTML download is still kept in `originals/`, and the guide asks for a JSON one.
- "All time" and media quality cannot be proven from the files. The report shows each download's first and
  last message date so the user can judge.
- The guide is in English and German. A later reminder after some months to make a fresh download is not
  planned.

### Import

- Accepts ZIP files (including multi-part sets) or already unpacked folders.
- The user picks them in an in-app file browser (a web page cannot hand the server a local path), starting in
  Downloads, or with `import <path>…` on the command line **(call)**.
- ZIPs are treated as untrusted: no paths outside the target, no links, limits on file count and unpacked size
  relative to free space. Missing parts of a set are reported when detectable.
- Importing the same files again changes nothing.

### Report

Per capsule and per import: chats, messages per year, first and last date, attachments found, **attachments
referenced but missing**, unreadable files, skipped records, unknown fields and message types, and files kept
but not yet readable. Counts only.

### Shape report

A text file for fixing the importer without sharing private data: field names, value types and counts, and
masked file layouts. Never values. Folder, file and ZIP names are masked (they contain people's and account
names), and so is any JSON key that is not on the list of known field names. The user reads it before sharing.

## Reading Meta's formats

- **Regular download:** `your_facebook_activity/messages/…/<chat>/message_N.json` with `participants` and
  `messages` (`sender_name`, `timestamp_ms`, `content`, attachment lists, `reactions`). The older layout without
  `your_facebook_activity/` is accepted too. Text is UTF-8 that was written out as Latin-1; the importer repairs
  it, and leaves strings that don't match this pattern untouched.
- **Encrypted chats download:** no reliable public description of its fields was found. Planning starts with
  one more search. With a reliable source, the importer is built and marked provisional. Without one, the files
  are stored in `originals/` and reported as "kept, not yet readable" until the shape report exists.
- Both readers are tolerant: unknown fields are ignored and counted, bad records are skipped and counted.
- Until checked against the real download, the README and the app say that format support is unverified.

### Merging

- Nothing is ever removed by an import: a message deleted before a later download stays.
- Within regular downloads, a chat is identified by Meta's chat folder id. A message is matched on chat,
  sender, millisecond timestamp, text and attachment kinds. Identical messages are counted: the capsule keeps
  as many as the download with the most.
- Where two downloads hold different-quality copies of an attachment, the larger one is shown.
- Changed messages are kept in both versions.
- **Between regular and encrypted downloads, merge only on certain evidence.** If it is unclear that two chats
  are the same, they stay separate. A duplicate is acceptable; a wrong merge or a lost message is not. People
  who share a name (including deleted accounts) are never merged by name alone. Better matching waits for the
  real data.

## Exploring

As in the WhatsApp app: chat list with live filter, chat view with day dividers and group sender names, the
month timeline, search across all chats and inside one (filters: me/others, date, media), jump to date, media
gallery and viewer, light and dark, English and German, phone-sized layout.

Messenger specifics: several attachments per message, stickers and GIFs, files, shared links, reactions,
calls, unsent and system messages. Shared links and anything else pointing to the internet are shown as saved
text; no previews or remote images are loaded, and a missing local file shows a placeholder. "Me" is detected
from the download's profile data, else the user picks it **(call)**.

## Running it

- `facebook-archive-explorer [capsule folder]`. Without a folder it reopens the last one; on first run the app
  offers to create one, suggesting `~/Facebook Capsule` **(call, so it works without typing a path)**.
- Options as in the WhatsApp app where they apply (`--port`, `--no-browser`, `--no-cache`, `--listen`,
  `--verbose`), plus `import`, `check` and `export` commands.
- Terminal output is counts only. Paths of Meta downloads are masked.

## Security

Reused: loopback only, Host and cross-site checks, strict content security policy, safe media serving, no
configuration from environment or working folder, private cache folder (and a private capsule folder).

The capsule is an **unencrypted** copy of private chats. The app, the guide and the README say so and advise an
encrypted disk and no shared or cloud-synced folder.

Changes the app itself makes inside the capsule (guide progress, adding the kit) update `checksums.sha256`
atomically, so a later check does not report them as damage.

🔴 **New risk:** unlike the WhatsApp app, this one has actions that write files and browse folders. These
require a random per-start token (carried by the URL the app opens), use non-GET requests where they change
anything, and are **switched off entirely with `--listen`**.

## Reused from the WhatsApp app

Copied and adapted, not shared as a library: web host and security middleware, media and UI serving, cache
paths, command-line handling, index and query approach, chat UI and timeline, tests for these, demo generator
infrastructure, privacy guard script, repo files, CI and release workflows.

## Demo data, docs and release

- A deterministic generator writes **fake Meta-shaped downloads** (including the broken text encoding,
  multi-part ZIPs, duplicates between downloads and missing files), which go through the real importer.
- A scripted showcase from that generator is the only source of screenshots. No screenshots of Meta's pages.
- README guide from request to second copy, own logo with no Meta assets, trademark note,
  `docs/architecture.md` with a diagram, `docs/format.md` (assumed Meta input; the capsule format).
- CI as in the WhatsApp repo; the privacy guard also blocks downloads and capsules. Releases from `v*` tags
  with checksums, signatures, attestations and the capsule kit.

## Testing

Tests cover: encoding repair, tolerant parsing, merge rules (nothing lost, repeat import changes nothing),
interrupted import, hostile ZIPs, checksum verification and export, rebuild from originals, reading older
capsule versions, token and `--listen` restrictions, shape report masking (planted fake names must not appear),
UI tests, end-to-end from fake download to search, and the offline kit build.

## Build order

1. Capsule and importer (command line). Real downloads can be preserved as soon as this works.
2. Viewer: index, search, timeline, media.
3. Guide, in-app import and report.
4. Export copy, check, capsule kit.
5. Showcase, README, logo, release.

## Left to the builder

JSON schema details for `data/`, index tables, UI layout of guide and report, ZIP limits, logo design.

## Open until the real download arrives

Actual field names and layout (both kinds), whether any chat identity links the two kinds, how large the data
is, whether Meta's current menus match the guide.
