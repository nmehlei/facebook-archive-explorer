using System.Text.Json;

namespace FacebookArchive.Import;

/// <summary>Tolerant JSON access shared by the readers: a wrong type counts as absent.</summary>
internal static class Json
{
    public static JsonDocument? Parse(Entry entry)
    {
        try
        {
            using var stream = entry.Open();
            return JsonDocument.Parse(stream, new JsonDocumentOptions { AllowTrailingCommas = true });
        }
        catch (Exception e) when (e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static JsonElement? Get(this JsonElement o, string name) =>
        o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var value) ? value : null;

    public static string? String(this JsonElement o, string name) =>
        o.Get(name) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;

    public static long? Long(this JsonElement o, string name) =>
        o.Get(name) is { ValueKind: JsonValueKind.Number } v && v.TryGetInt64(out var n) ? n : null;

    public static bool Bool(this JsonElement o, string name) => o.Get(name) is { ValueKind: JsonValueKind.True };

    public static IEnumerable<JsonElement> Items(this JsonElement o, string name) =>
        o.Get(name) is { ValueKind: JsonValueKind.Array } v ? v.EnumerateArray() : [];

    /// <summary>Participant lists hold either names or { "name": … } objects.</summary>
    public static IEnumerable<string> Names(this JsonElement o, string name) =>
        o.Items(name)
            .Select(p => p.ValueKind == JsonValueKind.String ? p.GetString() : p.String("name"))
            .OfType<string>();
}
