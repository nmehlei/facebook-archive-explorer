using System.Text.Json;

namespace FacebookArchive.Capsule;

public sealed record GuideFile(IReadOnlyList<string> Done, DateTimeOffset? CopiedUtc, string? CopiedTo);

/// <param name="Automatic">Proven by the capsule itself, so there is nothing to tick.</param>
public sealed record GuideStep(string Id, bool Done, bool Automatic);

/// <summary>Where the user is in the guided setup, kept in guide.json inside the capsule.</summary>
public static class GuideStore
{
    private const string FileName = "guide.json";

    public static readonly string[] Steps =
        ["request-regular", "request-e2ee", "save-files", "add-files", "check-report", "second-copy"];

    public static GuideFile Read(string root)
    {
        try
        {
            var file = Path.Combine(root, FileName);
            if (File.Exists(file))
            {
                return JsonSerializer.Deserialize<GuideFile>(File.ReadAllText(file), CapsuleStore.Json) is { Done: not null } guide
                    ? guide
                    : new([], null, null);
            }
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            // progress is convenience only: `check` reports the damage, the guide starts over
        }
        return new([], null, null);
    }

    public static void SetDone(CapsuleStore store, string step, bool done)
    {
        if (!Steps.Contains(step) || step == "second-copy")
        {
            throw new CapsuleException("this step cannot be ticked");
        }
        var guide = Read(store.Root);
        var ticked = guide.Done.Where(s => s != step).ToList();
        if (done)
        {
            ticked.Add(step);
        }
        Write(store, guide with { Done = ticked });
    }

    public static void RecordCopy(CapsuleStore store, string target, DateTimeOffset now) =>
        Write(store, Read(store.Root) with { CopiedUtc = now, CopiedTo = target });

    public static IReadOnlyList<GuideStep> Evaluate(Manifest manifest, ImportReport report, GuideFile guide)
    {
        bool Any(params string[] kinds) => report.Imports.Any(i => kinds.Contains(i.Kind));
        var imported = manifest.Imports.Count > 0;
        var copied = imported && guide.CopiedUtc >= manifest.Imports.Max(i => i.AddedUtc);

        return [.. Steps.Select(id =>
        {
            var proven = id switch
            {
                "request-regular" => Any("regular", "mixed"),
                "request-e2ee" => Any("e2ee", "mixed"),
                "save-files" or "add-files" => imported,
                "second-copy" => copied,
                _ => false,
            };
            var automatic = proven || id == "second-copy";
            return new GuideStep(id, proven || (!automatic && guide.Done.Contains(id)), automatic);
        })];
    }

    private static void Write(CapsuleStore store, GuideFile guide)
    {
        AtomicFile.Write(Path.Combine(store.Root, FileName), JsonSerializer.Serialize(guide, CapsuleStore.Json));
        Checksums.Set(store.Root, FileName);
    }
}
