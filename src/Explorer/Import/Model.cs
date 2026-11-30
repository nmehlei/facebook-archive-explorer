using System.Text.Json;

namespace FacebookArchive.Import;

public enum SourceKind { Regular, E2ee }

public enum AttachmentKind { Photo, Video, Audio, File, Gif, Sticker }

/// <summary><see cref="Ref"/> is Meta's reference; <see cref="MediaPath"/> is set once the file is in the capsule.</summary>
public sealed record Attachment(AttachmentKind Kind, string Ref, string? MediaPath = null, long Bytes = 0)
{
    /// <summary>Points to the internet: kept as text, never fetched.</summary>
    public static bool IsRemote(string reference) => reference.Contains("://", StringComparison.Ordinal);
}

public sealed record Share(string? Link, string? Text);

public sealed record Reaction(string Actor, string Emoji);

public sealed record Message(
    long TimestampMs,
    string Sender,
    string? Text,
    string? Type,
    bool Unsent,
    int? CallSeconds,
    Share? Share,
    IReadOnlyList<Reaction> Reactions,
    IReadOnlyList<Attachment> Attachments,
    IReadOnlyDictionary<string, JsonElement> Extra);

/// <summary>One chat as one download tells it.</summary>
public sealed record Chat(
    SourceKind Source,
    string? Key,
    string Title,
    IReadOnlyList<string> Participants,
    string Folder,
    string BaseDir,
    IReadOnlyList<Message> Messages);

/// <summary>Counts only. Dictionary keys are field names from the export, never values.</summary>
public sealed class ImportCounts
{
    public int UnreadableFiles { get; set; }
    public int SkippedRecords { get; set; }
    public int SkippedEntries { get; set; }
    public Dictionary<string, int> UnknownFields { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> UnknownTypes { get; } = new(StringComparer.Ordinal);

    public static void Bump(Dictionary<string, int> counts, string key) => counts[key] = counts.GetValueOrDefault(key) + 1;
}
