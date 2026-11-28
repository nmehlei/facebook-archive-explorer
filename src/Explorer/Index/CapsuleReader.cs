using System.Text.Json;
using FacebookArchive.Capsule;

namespace FacebookArchive.Index;

public sealed record CapsuleSnapshot(string Root, string CapsuleId, int Generation, string? Owner);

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
            throw new CapsuleException("the capsule is being changed");
        }
        var owner = index.TryGetProperty("owner", out var o) && o.ValueKind == JsonValueKind.String ? o.GetString() : null;
        return new(root, manifest.GetProperty("capsuleId").GetString()!, generation, owner);
    }

    private static JsonElement ReadJson(string path, string missing)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return JsonDocument.Parse(stream).RootElement.Clone();
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new CapsuleException(missing);
        }
    }
}
