using System.Text.Json;

namespace FacebookArchive.Import;

/// <summary>
/// The separate end-to-end encrypted chats download. PROVISIONAL: the shape comes from third-party parsers, not
/// from Meta, and has not been checked against a real download. Files are recognised by shape, not by name.
/// </summary>
public static class E2eeReader
{
    private static readonly HashSet<string> KnownFields = new(StringComparer.Ordinal)
    {
        "senderName", "text", "timestamp", "type", "isUnsent", "media", "reactions",
    };

    public static bool Recognises(JsonElement root) =>
        root.Items("messages").Any(m => m.String("senderName") is not null && m.Long("timestamp") is not null);

    /// <summary>A chat in a shape this version does not know: it must be counted, not passed over.</summary>
    private static bool LooksLikeAChat(JsonElement root) =>
        root.Items("messages").Any() && (root.Get("participants") is not null || root.Get("threadName") is not null);

    public static IEnumerable<Chat> Read(DownloadSet set, ImportCounts counts)
    {
        foreach (var entry in set.Entries)
        {
            if (!entry.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || RegularReader.IsMessageFile(entry.Path))
            {
                continue;
            }
            using var doc = Json.Parse(entry);
            if (doc is null)
            {
                counts.UnreadableFiles++;
                continue;
            }
            // the regular download's other data is not a chat: ignored, not "unreadable"
            if (!Recognises(doc.RootElement))
            {
                if (LooksLikeAChat(doc.RootElement))
                {
                    counts.UnreadableFiles++;
                }
                continue;
            }
            var slash = entry.Path.LastIndexOf('/');
            var baseDir = slash < 0 ? "" : entry.Path[..slash];
            var messages = new List<Message>();
            foreach (var element in doc.RootElement.Items("messages"))
            {
                if (ReadMessage(element, counts) is { } message)
                {
                    messages.Add(message);
                }
                else
                {
                    counts.SkippedRecords++;
                }
            }
            yield return new Chat(
                SourceKind.E2ee,
                null,
                doc.RootElement.String("threadName") ?? entry.Path[(slash + 1)..^".json".Length],
                [.. doc.RootElement.Names("participants").Distinct(StringComparer.Ordinal)],
                "e2ee",
                baseDir,
                [.. messages.OrderBy(m => m.TimestampMs)]);
        }
    }

    private static Message? ReadMessage(JsonElement m, ImportCounts counts)
    {
        if (m.Long("timestamp") is not { } timestamp)
        {
            return null;
        }
        if (timestamp < 100_000_000_000L)
        {
            timestamp *= 1000;
        }

        var extra = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in m.EnumerateObject())
        {
            if (!KnownFields.Contains(property.Name))
            {
                extra[property.Name] = property.Value.Clone();
                ImportCounts.Bump(counts.UnknownFields, property.Name);
            }
        }

        return new Message(
            timestamp,
            m.String("senderName") ?? "",
            m.String("text"),
            m.String("type"),
            m.Bool("isUnsent"),
            null,
            null,
            [.. m.Items("reactions").Select(r => new Reaction(r.String("actor") ?? "", r.String("reaction") ?? ""))],
            [.. m.Items("media").Select(x => x.String("uri")).OfType<string>().Select(uri => new Attachment(KindOf(uri), uri))],
            extra);
    }

    private static AttachmentKind KindOf(string uri) => Path.GetExtension(uri).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" or ".png" or ".webp" or ".heic" => AttachmentKind.Photo,
        ".gif" => AttachmentKind.Gif,
        ".mp4" or ".mov" or ".webm" => AttachmentKind.Video,
        ".m4a" or ".aac" or ".ogg" or ".opus" or ".mp3" or ".wav" => AttachmentKind.Audio,
        _ => AttachmentKind.File,
    };
}
