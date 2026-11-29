# Facebook capsule, format version 1

A copy of Facebook chats that can be read without Facebook and without the program that wrote it.
**It is not encrypted.** All text files are UTF-8.

## Layout

| Path | Content |
|---|---|
| `capsule.json` | `formatVersion`, `capsuleId`, `generation`, `imports[]` |
| `originals/<import>/zip/<n>/…` | ZIP files from Meta, exactly as downloaded |
| `originals/<import>/dir/<n>/…` | unpacked folders that were imported |
| `guide.json` | progress of the guided setup: `done[]`, `copiedUtc`, `copiedTo`, `checkedImports` |
| `data/index.json` | list of chats |
| `data/chats/NNNNNN.json` | one chat with all its messages |
| `data/report.json` | counts: what was read and what is missing |
| `media/<aa>/<sha256>.<ext>` | attachments, named by their SHA-256 (`<aa>` = its first two characters) |
| `app/` | optional: the capsule kit — the program, its source, dependencies and rebuild instructions (see `app/README.txt`) |
| `checksums.sha256` | SHA-256 of every file above |

`originals/` is the source. `data/` and `media/` are derived from it and can be rebuilt.

`imports[]`: `id`, `addedUtc`, `files[]` with `path`, `bytes`, `sha256`, and `skippedEntries` (links or unsafe
names in an imported folder that were not kept).

## data/index.json

`formatVersion`, `generation`, `owner` (your name in the profile, if known), `ownerPicture` (path in the capsule of
your newest profile picture, if the download had one; the download holds nobody else's), `chats[]` with `id`, `file`
(path below `data/`), `source` (`regular` or `e2ee`, the end-to-end encrypted download), `title`,
`participants[]`, `messageCount`, `firstMs`, `lastMs`.

## data/chats/NNNNNN.json

`id`, `source`, `title`, `participants[]`, `folders[]` (Meta's folder, e.g. `inbox`), `messages[]` oldest first:

| Field | Meaning |
|---|---|
| `timestampMs` | milliseconds since 1970-01-01 UTC |
| `sender` | name of the sender |
| `text` | message text |
| `type` | Meta's message type |
| `unsent` | true if the message was unsent |
| `callSeconds` | length of a call |
| `share` | `link`, `text` of a shared link |
| `reactions[]` | `actor`, `emoji` |
| `attachments[]` | `kind` (photo, video, audio, file, gif, sticker), `ref` (Meta's reference), `mediaPath` (path in the capsule; absent if the file was not in any download or `ref` is an internet address), `bytes` |
| `extra` | fields of the download this version did not understand, unchanged apart from text repair |

Absent fields mean "none".

The regular Facebook download writes text in a broken encoding; it is repaired here and left as it was in
`originals/`.

## Checksums

First line `# generation N`, then `<sha256>  <path>`. Check with `shasum -a 256 -c checksums.sha256` (the first
line is reported as a formatting warning).
