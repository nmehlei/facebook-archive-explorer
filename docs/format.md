# Formats

The capsule format is described in [`src/Explorer/Capsule/FORMAT.md`](../src/Explorer/Capsule/FORMAT.md), which
is also written into every capsule.

## Assumed input (not yet checked against a real download)

**Regular download (JSON):** `your_facebook_activity/messages/<folder>/<thread>/message_N.json` (older:
`messages/…`), newest first, `message_1` newest. `participants[].name`, `title`, `messages[]` with
`sender_name`, `timestamp_ms`, `content`, `type`, `is_unsent`, `call_duration`, `share{link,share_text}`,
`reactions[]{reaction,actor}`, `photos|videos|audio_files|files|gifs[]{uri}`, `sticker{uri}`. Strings are UTF-8
bytes written as one character each. Owner: `profile_information.json` → `profile_v2.name.full_name`.

**Encrypted-chats download (provisional, from third-party parsers):** one `*.json` per chat with
`participants[]`, `threadName`, `messages[]` with `senderName`, `text`, `timestamp` (ms), `type`, `isUnsent`,
`media[]{uri}`, `reactions[]{actor,reaction}`. Recognised by shape, not name. No text repair.

**Open until a real download is available:** all field names; whether anything links a chat of one kind to the
other (they are never merged); whether long encrypted chats are split into several files (parts would show as
separate chats).

## Search index (a cache, not a format to keep)

`<user cache>/facebook-archive-explorer/<capsule id>.sqlite`: tables `meta`, `chats`, `messages` and the FTS5 table
`messages_fts` (`unicode61 remove_diacritics 2`, prefix 2 and 3). It is rebuilt from `data/` when
`meta.generation` or `meta.schema` differs; deleting it is always safe. The capsule never depends on it.
