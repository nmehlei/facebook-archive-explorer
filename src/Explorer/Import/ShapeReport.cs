using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FacebookArchive.Import;

/// <summary>
/// What a download looks like, without what it says: file layouts, field names, types and counts. Folder, file and
/// key names are printed only if they are on a fixed list — anything else could be a person's name.
/// </summary>
public static partial class ShapeReport
{
    private static readonly HashSet<string> Folders = new(StringComparer.Ordinal)
    {
        "your_facebook_activity", "messages", "inbox", "archived_threads", "filtered_threads", "message_requests",
        "e2ee_cutover", "legacy_threads", "photos", "videos", "audio", "files", "gifs", "stickers_used", "media",
        "personal_information", "profile_information", "posts", "comments_and_reactions", "connections", "friends",
    };

    private static readonly HashSet<string> FileNames = new(StringComparer.Ordinal) { "profile_information.json" };

    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".json", ".html", ".jpg", ".jpeg", ".png", ".gif", ".webp", ".heic", ".mp4", ".mov", ".webm", ".m4a", ".aac",
        ".ogg", ".opus", ".mp3", ".wav", ".pdf", ".zip",
    };

    private static readonly HashSet<string> Keys = new(StringComparer.Ordinal)
    {
        "participants", "name", "title", "thread_path", "is_still_participant", "messages", "magic_words",
        "joinable_mode", "image", "thread_type", "creation_timestamp", "uri", "profile_v2", "full_name",
        "sender_name", "timestamp_ms", "content", "type", "is_unsent", "call_duration", "share", "link",
        "share_text", "reactions", "reaction", "actor", "photos", "videos", "audio_files", "files", "gifs",
        "sticker", "senderName", "text", "timestamp", "isUnsent", "media", "threadName",
        // seen in a real download
        "mode", "ip", "is_geoblocked_for_viewer", "is_unsent_image_by_messenger_kid_parent", "ai_stickers",
    };

    [GeneratedRegex(@"^message_\d+\.(json|html)$")]
    private static partial Regex MessageFileName();

    public static string Create(DownloadSet set)
    {
        var files = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var fields = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);
        int misEncoded = 0, unreadable = 0;

        foreach (var entry in set.Entries)
        {
            var pattern = Mask(entry.Path);
            files[pattern] = files.GetValueOrDefault(pattern) + 1;
            if (!entry.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            using var doc = Json.Parse(entry);
            if (doc is null)
            {
                unreadable++;
                continue;
            }
            if (!fields.TryGetValue(pattern, out var found))
            {
                fields[pattern] = found = new(StringComparer.Ordinal);
            }
            Walk(doc.RootElement, "", found, ref misEncoded);
        }

        var report = new StringBuilder("Shape report: names and counts only, no values. Read it before sharing it.\n");
        report.Append($"skipped entries: {set.SkippedEntries}\nunreadable: {unreadable}\nmis-encoded strings: {misEncoded}\n");
        foreach (var (pattern, count) in files)
        {
            report.Append($"\n{pattern} ×{count}\n");
            if (fields.TryGetValue(pattern, out var found))
            {
                foreach (var (field, times) in found)
                {
                    report.Append($"  {field} ×{times}\n");
                }
            }
        }
        return report.ToString();
    }

    private static string Mask(string path)
    {
        var parts = path.Split('/');
        for (var i = 0; i < parts.Length - 1; i++)
        {
            parts[i] = Folders.Contains(parts[i]) ? parts[i] : "<x>";
        }
        var name = parts[^1];
        var extension = Path.GetExtension(name);
        parts[^1] = MessageFileName().IsMatch(name) ? "message_<n>" + extension
            : FileNames.Contains(name) ? name
            : "<x>" + (Extensions.Contains(extension) ? extension.ToLowerInvariant() : "");
        return string.Join('/', parts);
    }

    private static void Walk(JsonElement value, string path, SortedDictionary<string, int> found, ref int misEncoded)
    {
        if (path.Length > 0)
        {
            var line = $"{path}: {TypeName(value.ValueKind)}";
            found[line] = found.GetValueOrDefault(line) + 1;
        }
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                {
                    var key = Keys.Contains(property.Name) ? property.Name : "<x>";
                    Walk(property.Value, path.Length == 0 ? key : $"{path}.{key}", found, ref misEncoded);
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                {
                    Walk(item, path + "[]", found, ref misEncoded);
                }
                break;
            case JsonValueKind.String:
                var text = value.GetString()!;
                if (Mojibake.Repair(text) != text)
                {
                    misEncoded++;
                }
                break;
        }
    }

    private static string TypeName(JsonValueKind kind) => kind switch
    {
        JsonValueKind.True or JsonValueKind.False => "boolean",
        _ => kind.ToString().ToLowerInvariant(),
    };
}
