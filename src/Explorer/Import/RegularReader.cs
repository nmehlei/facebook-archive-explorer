using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace FacebookArchive.Import;

/// <summary>
/// "Download your information" in JSON: …messages/&lt;folder&gt;/&lt;thread&gt;/message_N.json, newest first, with
/// every string written in broken encoding. Tried with one real download, which had no reactions, videos, GIFs, message types or unsent messages: those
/// are still read as publicly described.
/// </summary>
public static partial class RegularReader
{
    private static readonly (string Property, AttachmentKind Kind)[] AttachmentLists =
    [
        ("photos", AttachmentKind.Photo), ("videos", AttachmentKind.Video), ("audio_files", AttachmentKind.Audio),
        ("files", AttachmentKind.File), ("gifs", AttachmentKind.Gif),
    ];

    private static readonly HashSet<string> KnownFields = new(StringComparer.Ordinal)
    {
        "sender_name", "timestamp_ms", "content", "type", "is_unsent", "call_duration", "share", "reactions",
        "photos", "videos", "audio_files", "files", "gifs", "sticker",
    };

    private static readonly HashSet<string> KnownTypes = new(StringComparer.Ordinal)
    {
        "Generic", "Share", "Call", "Subscribe", "Unsubscribe",
    };

    [GeneratedRegex(@"(^|/)messages/(?<folder>[^/]+)/(?<thread>[^/]+)/message_(?<n>\d{1,9})\.json$")]
    private static partial Regex MessageFile();

    [GeneratedRegex(@"(^|/)messages/[^/]+/[^/]+/message_\d+\.html$")]
    private static partial Regex HtmlMessageFile();

    public static bool IsMessageFile(string path) => MessageFile().IsMatch(path);

    public static bool IsHtmlDownload(DownloadSet set) =>
        set.Entries.Any(e => HtmlMessageFile().IsMatch(e.Path)) && !set.Entries.Any(e => IsMessageFile(e.Path));

    public static string? ReadOwnerName(DownloadSet set)
    {
        var entry = set.Entries.FirstOrDefault(e => e.Path.EndsWith("profile_information/profile_information.json", StringComparison.Ordinal));
        if (entry is null)
        {
            return null;
        }
        using var doc = Json.Parse(entry);
        var name = doc?.RootElement.Get("profile_v2")?.Get("name")?.String("full_name");
        return name is null ? null : Mojibake.Repair(name);
    }

    /// <summary>
    /// Meta's albums of the owner's own profile pictures, newest picture first. The album name is in the download's
    /// language; other languages simply give no picture.
    /// </summary>
    public static IEnumerable<(string Ref, long Created)> ReadOwnerPictures(DownloadSet set)
    {
        var found = new List<(string, long)>();
        foreach (var entry in set.Entries.Where(e => AlbumFile().IsMatch(e.Path)))
        {
            using var doc = Json.Parse(entry);
            if (doc?.RootElement.String("name") is not { } name || !ProfileAlbums.Contains(Mojibake.Repair(name).Trim()))
            {
                continue;
            }
            found.AddRange(doc.RootElement.Items("photos")
                .Where(p => p.String("uri") is not null)
                .Select(p => (Mojibake.Repair(p.String("uri")!), p.Long("creation_timestamp") ?? 0)));
        }
        return found.OrderByDescending(p => p.Item2);
    }

    private static readonly HashSet<string> ProfileAlbums = new(StringComparer.OrdinalIgnoreCase)
    {
        "Profile pictures", "Profile photos", "Profilbilder", "Profilfotos",
    };

    [GeneratedRegex(@"(^|/)posts/(.+/)?[^/]+\.json$")]
    private static partial Regex AlbumFile();

    public static IEnumerable<Chat> Read(DownloadSet set, ImportCounts counts)
    {
        var threads = set.Entries
            .Select(e => (Entry: e, Match: MessageFile().Match(e.Path)))
            .Where(x => x.Match.Success)
            .GroupBy(x => x.Entry.Path[..x.Entry.Path.LastIndexOf('/')], StringComparer.Ordinal);

        foreach (var thread in threads)
        {
            var first = thread.First().Match;
            var key = Mojibake.Repair(first.Groups["thread"].Value);
            string? title = null;
            var participants = new List<string>();
            var messages = new List<Message>();

            // message_1 is the newest part and each file is newest first, so read both backwards
            foreach (var (entry, _) in thread.OrderByDescending(x => int.Parse(x.Match.Groups["n"].ValueSpan, CultureInfo.InvariantCulture)))
            {
                using var doc = Json.Parse(entry);
                if (doc is null || doc.RootElement.Get("messages") is not { ValueKind: JsonValueKind.Array } list)
                {
                    counts.UnreadableFiles++;
                    continue;
                }
                title ??= doc.RootElement.String("title") is { } t ? Mojibake.Repair(t) : null;
                participants.AddRange(doc.RootElement.Names("participants").Select(Mojibake.Repair));
                foreach (var element in list.EnumerateArray().Reverse())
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
            }
            if (title is null && participants.Count == 0 && messages.Count == 0)
            {
                continue;
            }
            yield return new Chat(
                SourceKind.Regular,
                key,
                title ?? key,
                [.. participants.Distinct(StringComparer.Ordinal)],
                first.Groups["folder"].Value,
                "",
                [.. messages.OrderBy(m => m.TimestampMs)]); // stable: ties keep file order
        }
    }

    private static Message? ReadMessage(JsonElement m, ImportCounts counts)
    {
        if (m.Long("timestamp_ms") is not { } timestamp)
        {
            return null;
        }
        string? Text(JsonElement o, string name) => o.String(name) is { } s ? Mojibake.Repair(s) : null;

        var type = Text(m, "type");
        if (type is not null && !KnownTypes.Contains(type))
        {
            ImportCounts.Bump(counts.UnknownTypes, type);
        }

        var attachments = new List<Attachment>();
        foreach (var (property, kind) in AttachmentLists)
        {
            attachments.AddRange(m.Items(property)
                .Select(item => Text(item, "uri"))
                .OfType<string>()
                .Select(uri => new Attachment(kind, uri)));
        }
        if (m.Get("sticker") is { } sticker && Text(sticker, "uri") is { } stickerUri)
        {
            attachments.Add(new Attachment(AttachmentKind.Sticker, stickerUri));
        }

        var extra = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in m.EnumerateObject())
        {
            if (!KnownFields.Contains(property.Name))
            {
                extra[property.Name] = Repair(property.Value);
                ImportCounts.Bump(counts.UnknownFields, property.Name);
            }
        }

        var share = m.Get("share") is { ValueKind: JsonValueKind.Object } s
            ? new Share(Text(s, "link"), Text(s, "share_text"))
            : null;

        return new Message(
            timestamp,
            Text(m, "sender_name") ?? "",
            Text(m, "content"),
            type,
            m.Bool("is_unsent"),
            m.Long("call_duration") is { } seconds ? (int)Math.Clamp(seconds, 0, int.MaxValue) : null,
            share,
            [.. m.Items("reactions").Select(r => new Reaction(Text(r, "actor") ?? "", Text(r, "reaction") ?? ""))],
            attachments,
            extra);
    }

    /// <summary>Repairs every string inside a value we do not otherwise understand.</summary>
    private static JsonElement Repair(JsonElement value)
    {
        static JsonNode? Walk(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.Object => new JsonObject(e.EnumerateObject()
                .DistinctBy(p => p.Name)
                .Select(p => KeyValuePair.Create(Mojibake.Repair(p.Name), Walk(p.Value)))),
            JsonValueKind.Array => new JsonArray([.. e.EnumerateArray().Select(Walk)]),
            JsonValueKind.String => JsonValue.Create(Mojibake.Repair(e.GetString()!)),
            JsonValueKind.Null => null,
            _ => JsonValue.Create(e.Clone()),
        };
        return JsonSerializer.SerializeToElement(Walk(value));
    }
}
