using System.Text.Json;
using FacebookArchive.Capsule;
using Microsoft.Data.Sqlite;

namespace FacebookArchive.Index;

public static class IndexBuilder
{
    /// <summary>The index file for this snapshot; built (into a temp file, then renamed) only when missing or outdated.</summary>
    public static string EnsureCurrent(CapsuleSnapshot snapshot, string? cacheDirectory = null, Action? beforeCommit = null)
    {
        var directory = cacheDirectory ?? CachePaths.BaseDirectory();
        CachePaths.EnsurePrivateDirectory(directory);
        var path = CachePaths.ForCapsule(snapshot.CapsuleId, directory);
        if (IsCurrent(path, snapshot))
        {
            return path;
        }
        var temp = $"{path}.{Guid.NewGuid():N}.building"; // unique: two instances may rebuild at once
        try
        {
            Build(snapshot, temp);
            beforeCommit?.Invoke();
            // an import may have swapped data/ while it was being read: never publish a mixed index
            if (CapsuleReader.Snapshot(snapshot.Root).Generation != snapshot.Generation)
            {
                throw new CapsuleChangingException();
            }
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            Delete(temp);
            throw;
        }
        return path;
    }

    private static bool IsCurrent(string path, CapsuleSnapshot snapshot)
    {
        if (!File.Exists(path))
        {
            return false;
        }
        try
        {
            using var c = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
            c.Open();
            var meta = new Dictionary<string, string>();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT key, value FROM meta";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                meta[r.GetString(0)] = r.GetString(1);
            }
            return meta.GetValueOrDefault("schema") == IndexSchema.Version.ToString()
                && meta.GetValueOrDefault("generation") == snapshot.Generation.ToString()
                && meta.GetValueOrDefault("complete") == "1";
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    private static void Build(CapsuleSnapshot snapshot, string path)
    {
        using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        Exec(db, "PRAGMA journal_mode = OFF; PRAGMA synchronous = OFF;");
        Exec(db, IndexSchema.Create);

        var dataDir = Path.Combine(snapshot.Root, "data");
        using var indexFile = File.OpenRead(Path.Combine(dataDir, "index.json"));
        using var index = JsonDocument.Parse(indexFile);
        foreach (var entry in index.RootElement.GetProperty("chats").EnumerateArray())
        {
            var file = entry.GetProperty("file").GetString()!;
            if (file.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(file))
            {
                throw new CapsuleException("the capsule's data index is not valid");
            }
            AddChat(db, Path.Combine(dataDir, file));
        }
        Exec(db, "INSERT INTO messages_fts(rowid, text, share_text, sender) SELECT rowid, text, share_text, sender FROM messages");
        using (var tx = db.BeginTransaction())
        {
            foreach (var (k, v) in new[] { ("schema", IndexSchema.Version.ToString()), ("generation", snapshot.Generation.ToString()), ("complete", "1") })
            {
                var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT INTO meta VALUES ($k, $v)";
                cmd.Parameters.AddWithValue("$k", k);
                cmd.Parameters.AddWithValue("$v", v);
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    private static void AddChat(SqliteConnection db, string file)
    {
        using var stream = File.OpenRead(file);
        using var doc = JsonDocument.Parse(stream);
        var chat = doc.RootElement;
        using var tx = db.BeginTransaction();

        var title = Str(chat, "title") ?? "";
        var messages = chat.TryGetProperty("messages", out var m) && m.ValueKind == JsonValueKind.Array ? m : default;
        var count = 0;
        var senders = new HashSet<string>(StringComparer.Ordinal);
        long? first = null, last = null;
        string? preview = null, previewNotice = null;
        long chatRow;
        using (var insert = db.CreateCommand())
        {
            insert.Transaction = tx;
            insert.CommandText = "INSERT INTO chats(id, source, title, title_folded, participants_json, message_count) VALUES ($id,$s,$t,$f,$p,0) RETURNING rowid";
            insert.Parameters.AddWithValue("$id", Str(chat, "id") ?? "");
            insert.Parameters.AddWithValue("$s", Str(chat, "source") ?? "regular");
            insert.Parameters.AddWithValue("$t", title);
            insert.Parameters.AddWithValue("$f", Fold(title));
            insert.Parameters.AddWithValue("$p", chat.TryGetProperty("participants", out var p) ? p.GetRawText() : "[]");
            chatRow = (long)insert.ExecuteScalar()!;
        }

        using var msg = db.CreateCommand();
        msg.Transaction = tx;
        msg.CommandText = """
            INSERT INTO messages(chat_rowid, ts, sender, text, type, unsent, call_seconds, share_link, share_text, reactions_json, attachments_json, has_media)
            VALUES ($c,$ts,$sender,$text,$type,$unsent,$call,$link,$stext,$react,$att,$media)
            """;
        var ps = new[] { "$c", "$ts", "$sender", "$text", "$type", "$unsent", "$call", "$link", "$stext", "$react", "$att", "$media" }
            .Select(n => { var q = msg.CreateParameter(); q.ParameterName = n; msg.Parameters.Add(q); return q; }).ToArray();

        if (messages.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in messages.EnumerateArray())
            {
                senders.Add(Str(item, "sender") ?? "");
                var ts = item.TryGetProperty("timestampMs", out var t) && t.TryGetInt64(out var v) ? v : 0;
                var text = Str(item, "text");
                var attachments = item.TryGetProperty("attachments", out var a) && a.ValueKind == JsonValueKind.Array && a.GetArrayLength() > 0 ? a : (JsonElement?)null;
                var share = item.TryGetProperty("share", out var s) && s.ValueKind == JsonValueKind.Object ? s : (JsonElement?)null;
                ps[0].Value = chatRow;
                ps[1].Value = ts;
                ps[2].Value = Str(item, "sender") ?? "";
                ps[3].Value = (object?)text ?? DBNull.Value;
                ps[4].Value = (object?)Str(item, "type") ?? DBNull.Value;
                ps[5].Value = item.TryGetProperty("unsent", out var u) && u.ValueKind == JsonValueKind.True ? 1 : 0;
                ps[6].Value = item.TryGetProperty("callSeconds", out var cs) && cs.TryGetInt32(out var secs) ? secs : DBNull.Value;
                ps[7].Value = share is { } sh ? (object?)Str(sh, "link") ?? DBNull.Value : DBNull.Value;
                ps[8].Value = share is { } sh2 ? (object?)Str(sh2, "text") ?? DBNull.Value : DBNull.Value;
                ps[9].Value = item.TryGetProperty("reactions", out var rx) && rx.ValueKind == JsonValueKind.Array && rx.GetArrayLength() > 0 ? rx.GetRawText() : DBNull.Value;
                ps[10].Value = attachments is { } at ? at.GetRawText() : DBNull.Value;
                ps[11].Value = attachments is null ? 0 : 1;
                msg.ExecuteNonQuery();
                count++;
                first = first is null ? ts : Math.Min(first.Value, ts);
                last = last is null ? ts : Math.Max(last.Value, ts);
                if (text is not null)
                {
                    // Facebook's own sentence about a missing file is shown in the app's words, not repeated
                    previewNotice = Queries.NoticeOf(text, Str(item, "sender") ?? "");
                    preview = previewNotice is null ? text : null;
                }
            }
        }

        using var update = db.CreateCommand();
        update.Transaction = tx;
        update.CommandText = "UPDATE chats SET message_count=$n, first_ms=$f, last_ms=$l, last_preview=$p, last_notice=$ln, is_group=$g, participant_count=$pc WHERE rowid=$r";
        var people = chat.TryGetProperty("participants", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
            : [];
        update.Parameters.AddWithValue("$g", IsGroup(title, people, senders.Count, Str(chat, "source") ?? "regular") ? 1 : 0);
        update.Parameters.AddWithValue("$pc", people.Count);
        update.Parameters.AddWithValue("$n", count);
        update.Parameters.AddWithValue("$f", (object?)first ?? DBNull.Value);
        update.Parameters.AddWithValue("$l", (object?)last ?? DBNull.Value);
        update.Parameters.AddWithValue("$p", preview is null ? DBNull.Value : preview.Length > 120 ? preview[..120] : preview);
        update.Parameters.AddWithValue("$ln", (object?)previewNotice ?? DBNull.Value);
        update.Parameters.AddWithValue("$r", chatRow);
        update.ExecuteNonQuery();
        tx.Commit();
    }

    /// <summary>
    /// More than two people, or more than two who spoke (others have left), or a title that is not the other person's
    /// name (a group renamed, with everyone else gone; known for regular downloads only). With nobody listed, only the speakers can tell.
    /// </summary>
    internal static bool IsGroup(string title, IReadOnlyList<string> participants, int senders, string source) =>
        participants.Count > 2 || senders > 2
        || (source == "regular" && participants.Count == 2 && !participants.Contains(title, StringComparer.Ordinal));

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Lower case without accents, for the chat-name filter.</summary>
    internal static string Fold(string text) =>
        new(text.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .Select(char.ToLowerInvariant).ToArray());

    private static void Exec(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static void Delete(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
