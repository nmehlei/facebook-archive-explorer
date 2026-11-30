using System.Text.Json;
using FacebookArchive.Capsule;

namespace FacebookArchive.Index;

/// <summary>The capsule is being (or was just) changed: ask again in a moment.</summary>
public sealed class CapsuleChangingException() : CapsuleException("the capsule is being changed");

public sealed record CapsuleSnapshot(string Root, string CapsuleId, int Generation, string? Owner, string? OwnerPicture = null);

/// <summary>Reads a capsule without locking or changing it.</summary>
public static class CapsuleReader
{
    public static CapsuleSnapshot Snapshot(string root)
    {
        var manifest = ReadJson(Path.Combine(root, "capsule.json"), "this folder is not a capsule");
        if (manifest.GetProperty("formatVersion").GetInt32() > CapsuleStore.FormatVersion)
        {
            throw new CapsuleException("this capsule is newer than this app");
        }
        var generation = manifest.GetProperty("generation").GetInt32();
        var index = ReadJson(Path.Combine(root, "data", "index.json"), "the capsule has no readable data yet");
        if (index.GetProperty("generation").GetInt32() != generation)
        {
            throw new CapsuleChangingException();
        }
        var owner = index.TryGetProperty("owner", out var o) && o.ValueKind == JsonValueKind.String ? o.GetString() : null;
        // the id becomes part of a file name in the cache folder: only a real GUID is accepted
        if (!Guid.TryParse(manifest.GetProperty("capsuleId").GetString(), out var id))
        {
            throw new CapsuleException("this folder is not a capsule");
        }
        var picture = index.TryGetProperty("ownerPicture", out var pic) && pic.ValueKind == JsonValueKind.String ? pic.GetString() : null;
        // only a file in the capsule's own media folder
        if (picture is not null && (!picture.StartsWith("media/", StringComparison.Ordinal) || picture.Contains("..", StringComparison.Ordinal)))
        {
            picture = null;
        }
        return new(root, id.ToString("D"), generation, owner, picture);
    }

    private static JsonElement ReadJson(string path, string missing)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return JsonDocument.Parse(stream).RootElement.Clone();
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException)
        {
            throw new CapsuleException(missing);
        }
    }
}
