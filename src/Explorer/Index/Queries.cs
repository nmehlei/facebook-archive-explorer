using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace FacebookArchive.Index;

/// <summary>A message id that is not (any more) in this chat, e.g. because the capsule changed since the page was loaded.</summary>
public sealed class CursorGoneException() : Exception("that message is not in this chat any more");

public sealed record ChatSummary(long Id, string Title, string Source, int MessageCount, long? FirstMs, long? LastMs, string? LastPreview, bool IsGroup = false, int ParticipantCount = 0, string AvatarSeed = "", string? LastNotice = null);

public sealed record ShareDto(string? Link, string? Text);

public sealed record ReactionDto(string Actor, string Emoji);

/// <summary><see cref="Url"/> is set only when the file is in the capsule; <see cref="Remote"/> refs are never loaded.</summary>
public sealed record AttachmentDto(string Kind, string Ref, string? Url, long Bytes, bool Remote);

public sealed record MessageDto(
    long Id, long Ts, string Sender, bool Mine, string? Text, string? Type, bool Unsent, int? CallSeconds,
    ShareDto? Share, IReadOnlyList<ReactionDto> Reactions, IReadOnlyList<AttachmentDto> Attachments,
    string? Notice = null);

public sealed record Page<T>(IReadOnlyList<T> Items, bool HasMoreBefore, bool HasMoreAfter);

public sealed record SearchHit(long ChatId, string ChatTitle, long MessageId, long Ts, string Sender, string Snippet);

public sealed record ChatHit(long Id, long Ts);

public sealed record TimelineDay(string Day, int Count);

public sealed record MediaItem(long MessageId, long Ts, string Kind, string Url, long Bytes);

public sealed record MediaPage(IReadOnlyList<MediaItem> Items, int Total);

/// <summary>Read-only questions to the index. Search text is never passed on as search syntax.</summary>
public sealed class Queries(SqliteConnection connection, string? owner)
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>Who "me" is, if the capsule or the user said so.</summary>
    public string? Owner => owner;

    public IReadOnlyList<ChatSummary> ListChats(string? filter)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT rowid, title, source, message_count, first_ms, last_ms, last_preview, is_group, participant_count,
                -- a person's picture comes from the name, the only thing group messages know too; groups, and
                -- private chats that share a name, from the chat's own id
                CASE WHEN is_group = 1 OR title = ''
                          OR (SELECT COUNT(*) FROM chats d WHERE d.is_group = 0 AND d.title = c.title) > 1
                     THEN id ELSE title END,
                last_notice
            FROM chats c
            WHERE $f = '' OR instr(title_folded, $f) > 0
            ORDER BY last_ms IS NULL, last_ms DESC, rowid
            """;
        cmd.Parameters.AddWithValue("$f", IndexBuilder.Fold(filter?.Trim() ?? ""));
        var chats = new List<ChatSummary>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            chats.Add(new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetInt32(3),
                r.IsDBNull(4) ? null : r.GetInt64(4), r.IsDBNull(5) ? null : r.GetInt64(5), r.IsDBNull(6) ? null : r.GetString(6), r.GetInt32(7) != 0, r.GetInt32(8), r.GetString(9), r.IsDBNull(10) ? null : r.GetString(10)));
        }
        return chats;
    }

    public IReadOnlyList<string> People()
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT sender FROM messages WHERE sender <> '' GROUP BY sender ORDER BY COUNT(*) DESC, sender LIMIT 200";
        var names = new List<string>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            names.Add(r.GetString(0));
        }
        return names;
    }

    /// <summary>
    /// Pages are ordered by (time, id). Without a cursor: the newest messages. <paramref name="around"/> is a message id,
    /// <paramref name="aroundTs"/> a time in ms; both give a window that has the message (or the first one at or after
    /// the time) in the middle.
    /// </summary>
    public Page<MessageDto> Messages(long chatId, long? before, long? after, long? around, long? aroundTs, int limit = 80)
    {
        limit = Math.Clamp(limit, 1, 200);
        if (before is { } b)
        {
            return Take(chatId, Cursor(chatId, b), inclusive: false, backwards: true, limit, true);
        }
        if (after is { } a)
        {
            return Take(chatId, Cursor(chatId, a), inclusive: false, backwards: false, limit, true);
        }
        (long Ts, long Id)? middle = around is { } m ? Cursor(chatId, m) : aroundTs is { } t ? (t, 0) : null;
        if (middle is { } at)
        {
            var older = Take(chatId, at, inclusive: false, backwards: true, limit / 2, false);
            var newer = Take(chatId, at, inclusive: true, backwards: false, limit - limit / 2, false);
            return new([.. older.Items, .. newer.Items], older.HasMoreBefore, newer.HasMoreAfter);
        }
        return Take(chatId, (long.MaxValue, long.MaxValue), inclusive: false, backwards: true, limit, false);
    }

    private (long Ts, long Id) Cursor(long chatId, long id)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT ts FROM messages WHERE rowid=$id AND chat_rowid=$c";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$c", chatId);
        return cmd.ExecuteScalar() is long ts ? (ts, id) : throw new CursorGoneException();
    }

    private Page<MessageDto> Take(long chatId, (long Ts, long Id) from, bool inclusive, bool backwards, int limit, bool otherSideHasMore)
    {
        using var cmd = connection.CreateCommand();
        var cmp = backwards ? (inclusive ? "<=" : "<") : (inclusive ? ">=" : ">");
        cmd.CommandText = $"""
            SELECT rowid, ts, sender, text, type, unsent, call_seconds, share_link, share_text, reactions_json, attachments_json
            FROM messages WHERE chat_rowid=$c AND (ts, rowid) {cmp} ($ts, $id)
            ORDER BY ts {(backwards ? "DESC" : "ASC")}, rowid {(backwards ? "DESC" : "ASC")} LIMIT $n
            """;
        cmd.Parameters.AddWithValue("$c", chatId);
        cmd.Parameters.AddWithValue("$ts", from.Ts);
        cmd.Parameters.AddWithValue("$id", from.Id);
        cmd.Parameters.AddWithValue("$n", limit + 1);
        var items = new List<MessageDto>();
        using (var r = cmd.ExecuteReader())
        {
            while (r.Read())
            {
                items.Add(ToDto(r));
            }
        }
        var more = items.Count > limit;
        if (more)
        {
            items.RemoveAt(items.Count - 1);
        }
        if (backwards)
        {
            items.Reverse();
        }
        return backwards ? new(items, more, otherSideHasMore || from.Ts != long.MaxValue) : new(items, otherSideHasMore || from.Ts != long.MinValue, more);
    }

    private MessageDto ToDto(SqliteDataReader r)
    {
        var sender = r.GetString(2);
        var share = !r.IsDBNull(7) || !r.IsDBNull(8)
            ? new ShareDto(r.IsDBNull(7) ? null : r.GetString(7), r.IsDBNull(8) ? null : r.GetString(8))
            : null;
        var text = r.IsDBNull(3) ? null : r.GetString(3);
        var notice = NoticeOf(text, sender);
        return new(r.GetInt64(0), r.GetInt64(1), sender, owner is not null && sender == owner,
            notice is null ? text : null, r.IsDBNull(4) ? null : r.GetString(4), r.GetInt32(5) != 0,
            r.IsDBNull(6) ? null : r.GetInt32(6), share,
            r.IsDBNull(9) ? [] : ParseReactions(r.GetString(9)),
            r.IsDBNull(10) ? [] : ParseAttachments(r.GetString(10)), notice);
    }

    /// <summary>
    /// Facebook writes "You sent an attachment." into messages whose file it did not keep. The wording is the
    /// download's language and says who sent it, so it counts only when it is about the message's own sender.
    /// </summary>
    internal static string? NoticeOf(string? text, string sender)
    {
        if (text is null || text.Length > sender.Length + 40)
        {
            return null;
        }
        foreach (var (who, kind, phrases) in new[]
        {
            ("Du hast ", "attachment", new[] { "einen Anhang gesendet." }),
            ("You sent ", "attachment", new[] { "an attachment." }),
            ("Du hast ", "link", new[] { "einen Link gesendet.", "einen Link geteilt." }),
            ("You sent ", "link", new[] { "a link." }),
        })
        {
            if (text.StartsWith(who, StringComparison.Ordinal) && phrases.Any(p => text == who + p))
            {
                return kind;
            }
        }
        if (sender.Length > 0 && text.StartsWith(sender + " ", StringComparison.Ordinal))
        {
            return text[(sender.Length + 1)..] switch
            {
                "hat einen Anhang gesendet." or "sent an attachment." => "attachment",
                "hat einen Link gesendet." or "hat einen Link geteilt." or "sent a link." => "link",
                _ => null,
            };
        }
        return null;
    }

    private static IReadOnlyList<ReactionDto> ParseReactions(string json)
    {
        var list = new List<ReactionDto>();
        foreach (var e in JsonDocument.Parse(json).RootElement.EnumerateArray())
        {
            list.Add(new(Text(e, "actor") ?? "", Text(e, "emoji") ?? ""));
        }
        return list;
    }

    private static IReadOnlyList<AttachmentDto> ParseAttachments(string json)
    {
        var list = new List<AttachmentDto>();
        foreach (var e in JsonDocument.Parse(json).RootElement.EnumerateArray())
        {
            var reference = Text(e, "ref") ?? "";
            var remote = reference.Contains("://", StringComparison.Ordinal);
            var media = Text(e, "mediaPath");
            var url = !remote && media is not null && media.StartsWith("media/", StringComparison.Ordinal) && !media.Contains("..", StringComparison.Ordinal)
                ? "/" + media
                : null;
            list.Add(new(Text(e, "kind") ?? "file", reference, url, e.TryGetProperty("bytes", out var b) && b.TryGetInt64(out var n) ? n : 0, remote));
        }
        return list;
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Every word becomes a quoted prefix term, so quotes, operators and column names are plain text.</summary>
    internal static string? MatchExpression(string? text)
    {
        var words = (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return null;
        }
        var sb = new StringBuilder();
        foreach (var word in words)
        {
            sb.Append(sb.Length > 0 ? " " : "").Append('"').Append(word.Replace("\"", "\"\"")).Append("\"*");
        }
        return sb.ToString();
    }

    public (IReadOnlyList<SearchHit> Hits, int Total) Search(
        string? text, long? chatId, bool? mine, long? fromMs, long? toMs, bool? hasMedia, int offset, int limit = 50)
    {
        var match = MatchExpression(text);
        if (match is null)
        {
            return ([], 0);
        }
        var where = new StringBuilder("messages_fts MATCH $q");
        var args = new List<(string, object)> { ("$q", match) };
        void Add(string clause, string name, object value)
        {
            where.Append(" AND ").Append(clause);
            args.Add((name, value));
        }
        if (chatId is { } c)
        {
            Add("m.chat_rowid = $chat", "$chat", c);
        }
        if (mine is { } me)
        {
            Add(me ? "m.sender = $owner" : "m.sender <> $owner", "$owner", owner ?? "\u0000");
        }
        if (fromMs is { } f)
        {
            Add("m.ts >= $from", "$from", f);
        }
        if (toMs is { } t)
        {
            Add("m.ts <= $to", "$to", t);
        }
        if (hasMedia == true)
        {
            where.Append(" AND m.has_media = 1");
        }
        try
        {
            using var count = connection.CreateCommand();
            count.CommandText = $"SELECT COUNT(*) FROM messages_fts JOIN messages m ON m.rowid = messages_fts.rowid WHERE {where}";
            Bind(count, args);
            var total = Convert.ToInt32(count.ExecuteScalar());

            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"""
                SELECT m.chat_rowid, c.title, m.rowid, m.ts, m.sender, snippet(messages_fts, -1, char(1), char(2), '…', 14)
                FROM messages_fts JOIN messages m ON m.rowid = messages_fts.rowid JOIN chats c ON c.rowid = m.chat_rowid
                WHERE {where} ORDER BY m.ts DESC, m.rowid DESC LIMIT $limit OFFSET $offset
                """;
            Bind(cmd, args);
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 200));
            cmd.Parameters.AddWithValue("$offset", Math.Max(offset, 0));
            var hits = new List<SearchHit>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                hits.Add(new(r.GetInt64(0), r.GetString(1), r.GetInt64(2), r.GetInt64(3), r.GetString(4), r.IsDBNull(5) ? "" : r.GetString(5)));
            }
            return (hits, total);
        }
        catch (SqliteException)
        {
            return ([], 0); // an expression the search engine still refuses: no result, never an error page
        }
    }

    public IReadOnlyList<ChatHit> SearchInChat(long chatId, string? text)
    {
        var match = MatchExpression(text);
        if (match is null)
        {
            return [];
        }
        try
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT m.rowid, m.ts FROM messages_fts JOIN messages m ON m.rowid = messages_fts.rowid
                WHERE messages_fts MATCH $q AND m.chat_rowid = $c ORDER BY m.ts, m.rowid LIMIT 5000
                """;
            cmd.Parameters.AddWithValue("$q", match);
            cmd.Parameters.AddWithValue("$c", chatId);
            var hits = new List<ChatHit>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                hits.Add(new(r.GetInt64(0), r.GetInt64(1)));
            }
            return hits;
        }
        catch (SqliteException)
        {
            return [];
        }
    }

    /// <summary>Messages per local day; <paramref name="offsetMinutes"/> is the browser's offset from UTC.</summary>
    public IReadOnlyList<TimelineDay> Timeline(long chatId, int offsetMinutes)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT strftime('%Y-%m-%d', (ts / 1000) + $off * 60, 'unixepoch') AS day, COUNT(*) FROM messages
            WHERE chat_rowid = $c AND ts BETWEEN -62135596800000 AND 253402300799000
            GROUP BY day ORDER BY day
            """;
        cmd.Parameters.AddWithValue("$c", chatId);
        cmd.Parameters.AddWithValue("$off", Math.Clamp(offsetMinutes, -1440, 1440));
        var days = new List<TimelineDay>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            days.Add(new(r.GetString(0), r.GetInt32(1)));
        }
        return days;
    }

    /// <summary>Photos, videos and the like that are really in the capsule, newest first.</summary>
    public MediaPage Media(long chatId, int offset, int limit = 60)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT rowid, ts, attachments_json FROM messages WHERE chat_rowid=$c AND has_media=1 ORDER BY ts DESC, rowid DESC";
        cmd.Parameters.AddWithValue("$c", chatId);
        var items = new List<MediaItem>();
        var total = 0;
        offset = Math.Max(offset, 0);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            foreach (var a in ParseAttachments(r.GetString(2)).Where(a => a.Url is not null && a.Kind is "photo" or "video" or "gif" or "sticker"))
            {
                if (total >= offset && items.Count < limit)
                {
                    items.Add(new(r.GetInt64(0), r.GetInt64(1), a.Kind, a.Url!, a.Bytes));
                }
                total++;
            }
        }
        return new(items, total);
    }

    private static void Bind(SqliteCommand cmd, List<(string, object)> args)
    {
        foreach (var (name, value) in args)
        {
            cmd.Parameters.AddWithValue(name, value);
        }
    }
}
