namespace FacebookArchive.Index;

public static class IndexSchema
{
    /// <summary>Bump whenever tables, tokenizer or reading rules change: older indexes are rebuilt.</summary>
    public const int Version = 3;

    public const string Create = """
        CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
        CREATE TABLE chats (
            rowid INTEGER PRIMARY KEY,
            id TEXT NOT NULL,
            source TEXT NOT NULL,
            title TEXT NOT NULL,
            title_folded TEXT NOT NULL,
            participants_json TEXT NOT NULL,
            message_count INTEGER NOT NULL,
            first_ms INTEGER,
            last_ms INTEGER,
            last_preview TEXT,
            last_notice TEXT,
            is_group INTEGER NOT NULL DEFAULT 0,
            participant_count INTEGER NOT NULL DEFAULT 0);
        CREATE TABLE messages (
            rowid INTEGER PRIMARY KEY,
            chat_rowid INTEGER NOT NULL,
            ts INTEGER NOT NULL,
            sender TEXT NOT NULL,
            text TEXT,
            type TEXT,
            unsent INTEGER NOT NULL,
            call_seconds INTEGER,
            share_link TEXT,
            share_text TEXT,
            reactions_json TEXT,
            attachments_json TEXT,
            has_media INTEGER NOT NULL);
        CREATE INDEX messages_chat_ts ON messages(chat_rowid, ts, rowid);
        CREATE VIRTUAL TABLE messages_fts USING fts5(
            text, share_text, sender,
            tokenize = 'unicode61 remove_diacritics 2',
            prefix = '2 3');
        """;
}
