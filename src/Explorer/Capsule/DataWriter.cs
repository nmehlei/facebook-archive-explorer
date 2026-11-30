using System.Text.Json;
using FacebookArchive.Import;

namespace FacebookArchive.Capsule;

public sealed record ImportSummary(string Id, string Kind, int Chats, int Messages, DateTimeOffset? First, DateTimeOffset? Last);

/// <summary>Counts only. Dictionary keys are field names from the export.</summary>
public sealed record ImportReport(
    int Chats,
    int Messages,
    IReadOnlyDictionary<int, int> MessagesPerYear,
    DateTimeOffset? First,
    DateTimeOffset? Last,
    int Attachments,
    int MissingAttachments,
    int RemoteReferences,
    int UnreadableFiles,
    int SkippedRecords,
    int SkippedEntries,
    IReadOnlyDictionary<string, int> UnknownFields,
    IReadOnlyDictionary<string, int> UnknownTypes,
    int HtmlImports,
    int UnreadImports,
    IReadOnlyList<ImportSummary> Imports);

internal static class DataWriter
{
    public static ImportReport Write(
        string directory, int generation, string? owner, string? ownerPicture, IReadOnlyList<MergedChat> chats, ImportCounts counts, IReadOnlyList<ImportSummary> imports)
    {
        CapsuleStore.CreatePrivateDirectory(Path.Combine(directory, "chats"));
        var index = new List<object>();
        for (var i = 0; i < chats.Count; i++)
        {
            var chat = chats[i];
            var file = $"chats/{i + 1:D6}.json";
            Save(Path.Combine(directory, file), chat);
            index.Add(new
            {
                chat.Id,
                File = file,
                chat.Source,
                chat.Title,
                chat.Participants,
                MessageCount = chat.Messages.Count,
                FirstMs = chat.Messages.Count > 0 ? chat.Messages[0].TimestampMs : (long?)null,
                LastMs = chat.Messages.Count > 0 ? chat.Messages[^1].TimestampMs : (long?)null,
            });
        }
        Save(Path.Combine(directory, "index.json"),
            new { FormatVersion = CapsuleStore.FormatVersion, Generation = generation, Owner = owner, OwnerPicture = ownerPicture, Chats = index });

        var messages = chats.SelectMany(c => c.Messages).ToList();
        var attachments = messages.SelectMany(m => m.Attachments).ToList();
        var (first, last) = Range(messages);
        var report = new ImportReport(
            chats.Count,
            messages.Count,
            new SortedDictionary<int, int>(messages.GroupBy(m => At(m.TimestampMs).Year).ToDictionary(g => g.Key, g => g.Count())),
            first,
            last,
            attachments.Count,
            attachments.Count(a => a.MediaPath is null && !Attachment.IsRemote(a.Ref)),
            attachments.Count(a => Attachment.IsRemote(a.Ref)),
            counts.UnreadableFiles,
            counts.SkippedRecords,
            counts.SkippedEntries,
            counts.UnknownFields,
            counts.UnknownTypes,
            imports.Count(i => i.Kind == "html"),
            imports.Count(i => i.Kind == "unread"),
            imports);
        Save(Path.Combine(directory, "report.json"), report);
        return report;
    }

    public static (DateTimeOffset? First, DateTimeOffset? Last) Range(IReadOnlyList<Message> messages) =>
        messages.Count == 0
            ? (null, null)
            : (At(messages.Min(m => m.TimestampMs)), At(messages.Max(m => m.TimestampMs)));

    private static DateTimeOffset At(long ms) =>
        DateTimeOffset.FromUnixTimeMilliseconds(Math.Clamp(ms, 0, 253_402_300_799_999));

    private static void Save<T>(string path, T value)
    {
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, value, CapsuleStore.Json);
        stream.Flush(flushToDisk: true);
    }
}
