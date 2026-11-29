using System.Text.Json;

namespace FacebookArchive.Tests;

/// <summary>Writes the data/ part of a capsule by hand, for index and viewer tests that need exact messages.</summary>
internal static class FakeCapsule
{
    public sealed record Msg(long Ts, string Sender, string? Text, object[]? Attachments = null);

    public static void Write(string root, int generation, string? owner, params (string Title, Msg[] Messages)[] chats) =>
        Write(root, generation, owner, null, chats);

    /// <param name="participants">By chat title; chats without an entry have none listed.</param>
    public static void Write(string root, int generation, string? owner, Dictionary<string, string[]>? participants, params (string Title, Msg[] Messages)[] chats)
    {
        Directory.CreateDirectory(Path.Combine(root, "data", "chats"));
        File.WriteAllText(Path.Combine(root, "capsule.json"),
            JsonSerializer.Serialize(new { formatVersion = 1, capsuleId = "11111111-2222-3333-4444-555555555555", generation, imports = Array.Empty<object>() }));
        var index = new List<object>();
        for (var i = 0; i < chats.Length; i++)
        {
            var file = $"chats/{i + 1:D6}.json";
            using (var stream = File.Create(Path.Combine(root, "data", file)))
            using (var w = new Utf8JsonWriter(stream))
            {
                w.WriteStartObject();
                w.WriteString("id", $"chat{i}");
                w.WriteString("source", "regular");
                w.WriteString("title", chats[i].Title);
                w.WriteStartArray("participants");
                foreach (var name in participants?.GetValueOrDefault(chats[i].Title) ?? [])
                {
                    w.WriteStringValue(name);
                }
                w.WriteEndArray();
                w.WriteStartArray("messages");
                foreach (var m in chats[i].Messages)
                {
                    w.WriteStartObject();
                    w.WriteNumber("timestampMs", m.Ts);
                    w.WriteString("sender", m.Sender);
                    if (m.Text is not null)
                    {
                        w.WriteString("text", m.Text);
                    }
                    if (m.Attachments is not null)
                    {
                        w.WritePropertyName("attachments");
                        JsonSerializer.Serialize(w, m.Attachments);
                    }
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            index.Add(new { id = $"chat{i}", file, source = "regular", title = chats[i].Title, participants = Array.Empty<string>(), messageCount = chats[i].Messages.Length });
        }
        File.WriteAllText(Path.Combine(root, "data", "index.json"),
            JsonSerializer.Serialize(new { formatVersion = 1, generation, owner, chats = index }));
    }
}
