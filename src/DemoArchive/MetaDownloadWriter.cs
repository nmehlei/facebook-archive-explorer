using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace FacebookArchive.Demo;

/// <summary>
/// Invented downloads shaped like Meta's, including the broken text encoding, a split thread, attachments in
/// another part, a missing attachment and an encrypted-chat download. Every person is fictional.
/// </summary>
public static class MetaDownloadWriter
{
    private const string Inbox = "your_facebook_activity/messages/inbox";
    private const string Owner = "Kim Beispiel";

    // 1x1 PNG
    private static readonly byte[] Picture = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    public static IReadOnlyList<string> Write(string directory)
    {
        Directory.CreateDirectory(directory);
        var mara = $"{Inbox}/maramuster_1001";
        var group = $"{Inbox}/lighthouseclub_1002";

        var part1 = Zip(directory, "facebook-demo-part-1.zip",
            ("personal_information/profile_information/profile_information.json",
                Meta(new { profile_v2 = new { name = new { full_name = Owner } } })),
            ($"{mara}/message_1.json", Thread("Mara Muster", ["Mara Muster", Owner],
                Msg("Mara Muster", 1_650_000_300_000, "Grüße vom Meer 👍"),
                Msg(Owner, 1_650_000_200_000, null, photos: [$"{mara}/photos/lighthouse.png"]))),
            ($"{mara}/message_2.json", Thread("Mara Muster", ["Mara Muster", Owner],
                Msg(Owner, 1_400_000_000_000, "Hallo Mara"))),
            ($"{group}/message_1.json", Thread("Lighthouse Club", ["Mara Muster", "Jörg Beispiel", Owner],
                Msg("Jörg Beispiel", 1_600_000_000_000, "Wer kommt mit?", photos: [$"{group}/photos/missing.png"]))));

        var part2 = Zip(directory, "facebook-demo-part-2.zip",
            ($"{mara}/photos/lighthouse.png", Picture));

        var encrypted = Zip(directory, "messages-demo.zip",
            ("Mara Muster_1.json", Utf8(new
            {
                participants = new[] { "Mara Muster", Owner },
                threadName = "Mara Muster_1",
                messages = new object[]
                {
                    new { senderName = "Mara Muster", text = "Neu und verschlüsselt 🌊", timestamp = 1_720_000_000_000, type = "text", isUnsent = false, media = Array.Empty<object>(), reactions = Array.Empty<object>() },
                    new { senderName = Owner, text = "", timestamp = 1_720_000_100_000, type = "media", isUnsent = false, media = new[] { new { uri = "./media/boat.png" } }, reactions = Array.Empty<object>() },
                },
            })),
            ("media/boat.png", Picture));

        return [part1, part2, encrypted];
    }

    private static object Msg(string sender, long ts, string? content, string[]? photos = null) => new Dictionary<string, object?>
    {
        ["sender_name"] = sender,
        ["timestamp_ms"] = ts,
        ["content"] = content,
        ["photos"] = photos?.Select(uri => new { uri }).ToArray(),
        ["type"] = "Generic",
    }.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value);

    private static byte[] Thread(string title, string[] participants, params object[] messages) => Meta(new
    {
        participants = participants.Select(name => new { name }),
        messages,
        title,
    });

    private static byte[] Utf8(object value) => JsonSerializer.SerializeToUtf8Bytes(value);

    /// <summary>Like the real export: every UTF-8 byte written as a character of its own.</summary>
    private static byte[] Meta(object value)
    {
        var node = JsonSerializer.SerializeToNode(value)!;
        return Encoding.UTF8.GetBytes(Break(node).ToJsonString());
    }

    private static System.Text.Json.Nodes.JsonNode Break(System.Text.Json.Nodes.JsonNode node)
    {
        switch (node)
        {
            case System.Text.Json.Nodes.JsonObject o:
                return new System.Text.Json.Nodes.JsonObject(o.Select(p =>
                    KeyValuePair.Create(p.Key, p.Value is null ? null : (System.Text.Json.Nodes.JsonNode?)Break(p.Value))));
            case System.Text.Json.Nodes.JsonArray a:
                return new System.Text.Json.Nodes.JsonArray([.. a.Select(x => x is null ? null : Break(x))]);
            default:
                return node.GetValueKind() == JsonValueKind.String
                    ? System.Text.Json.Nodes.JsonValue.Create(Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(node.GetValue<string>())))!
                    : node.DeepClone();
        }
    }

    private static string Zip(string directory, string name, params (string Path, byte[] Content)[] entries)
    {
        var file = System.IO.Path.Combine(directory, name);
        File.Delete(file);
        using var zip = ZipFile.Open(file, ZipArchiveMode.Create);
        foreach (var (path, content) in entries)
        {
            using var stream = zip.CreateEntry(path).Open();
            stream.Write(content);
        }
        return file;
    }
}
