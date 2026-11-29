using System.Text.Json;

namespace FacebookArchive.Capsule;

public sealed record OriginalFile(string Path, long Bytes, string Sha256);

/// <param name="SkippedEntries">Links and unsafe names of a folder input, which could not be kept.</param>
public sealed record ImportEntry(string Id, DateTimeOffset AddedUtc, IReadOnlyList<OriginalFile> Files, int SkippedEntries = 0);

public sealed record Manifest(int FormatVersion, Guid CapsuleId, int Generation, IReadOnlyList<ImportEntry> Imports);

/// <summary>A problem to show the user. Messages never contain names from downloads.</summary>
public class CapsuleException(string message) : Exception(message);

/// <summary>The capsule folder: layout, manifest, single-writer lock and recovery after an interrupted change.</summary>
public sealed class CapsuleStore : IDisposable
{
    public const int FormatVersion = 1;
    private const string ManifestFile = "capsule.json";

    /// <summary>Marks originals/&lt;id&gt; as not yet committed; only such a folder may be removed by recovery.</summary>
    internal const string PendingMarker = ".pending";

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // readable umlauts
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly FileStream _lock;

    private CapsuleStore(string root, FileStream fileLock)
    {
        Root = root;
        _lock = fileLock;
        Manifest = null!;
    }

    public string Root { get; }
    public Manifest Manifest { get; private set; }

    private string In(string relative) => Path.Combine(Root, relative);

    public static CapsuleStore OpenOrCreate(string root)
    {
        root = Path.GetFullPath(root);
        if (File.Exists(Path.Combine(root, ManifestFile)))
        {
            return Open(root);
        }
        if (File.Exists(root) || (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any(e => !Checksums.IsLitter(e))))
        {
            throw new CapsuleException($"not a capsule and not empty: {root}");
        }
        CreatePrivateDirectory(root);
        MakePrivate(root); // a folder the user made beforehand is usually readable by others
        // the manifest goes first: from here on an interrupted creation is a capsule that Open can complete
        AtomicFile.Write(Path.Combine(root, ManifestFile), JsonSerializer.Serialize(new Manifest(FormatVersion, Guid.NewGuid(), 0, []), Json));
        return Open(root);
    }

    public static CapsuleStore Open(string root)
    {
        root = Path.GetFullPath(root);
        if (!File.Exists(Path.Combine(root, ManifestFile)))
        {
            throw new CapsuleException($"no capsule at {root}");
        }
        FileStream fileLock;
        try
        {
            fileLock = new FileStream(Path.Combine(root, ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new CapsuleException("the capsule is in use by another instance (or cannot be written)");
        }
        var store = new CapsuleStore(root, fileLock);
        try
        {
            store.Manifest = store.ReadManifest();
            store.Recover();
        }
        catch
        {
            store.Dispose();
            throw;
        }
        return store;
    }

    /// <summary>Swaps in new data. Writing capsule.json is the commit point.</summary>
    public void Commit(Manifest next, string stagedDataDir)
    {
        if (Directory.Exists(In("data")))
        {
            Directory.Move(In("data"), In("data.old"));
        }
        Directory.Move(stagedDataDir, In("data"));
        AtomicFile.Write(In(ManifestFile), JsonSerializer.Serialize(next, Json));
        Manifest = next;
        WriteFormatDescription(); // the description must match what this version has just written
        ClearPendingMarkers();
        RefreshChecksums();
        if (Directory.Exists(In("data.old")))
        {
            Directory.Delete(In("data.old"), recursive: true);
        }
    }

    /// <summary>
    /// Rewrites checksums.sha256. Originals keep the hashes of the manifest and media the hash in its name, so a
    /// damaged or lost file is never accepted as the new truth.
    /// </summary>
    public void RefreshChecksums()
    {
        var known = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (path, hash) in Checksums.Read(Root))
        {
            if (path.StartsWith("app/", StringComparison.Ordinal) || path == "guide.json")
            {
                known[path] = hash;
            }
        }
        foreach (var file in Manifest.Imports.SelectMany(i => i.Files))
        {
            known[file.Path] = file.Sha256;
        }
        if (Directory.Exists(In("media")))
        {
            foreach (var file in Directory.EnumerateFiles(In("media"), "*", SearchOption.AllDirectories))
            {
                var hash = Path.GetFileNameWithoutExtension(file);
                if (hash.Length == 64 && hash.All(char.IsAsciiHexDigitLower))
                {
                    known[Path.GetRelativePath(Root, file).Replace(Path.DirectorySeparatorChar, '/')] = hash;
                }
            }
        }
        Checksums.Write(Root, Manifest.Generation, known);
    }

    private void WriteFormatDescription()
    {
        using var source = typeof(CapsuleStore).Assembly.GetManifestResourceStream("FORMAT.md")!;
        using var target = File.Create(In("FORMAT.md"));
        source.CopyTo(target);
    }

    public void Dispose() => _lock.Dispose();

    internal static void CreatePrivateDirectory(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private static void MakePrivate(string directory)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        try
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // e.g. a file system without permissions
        }
    }

    private Manifest ReadManifest()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(In(ManifestFile)));
            if (doc.RootElement.GetProperty("formatVersion").GetInt32() > FormatVersion)
            {
                throw new CapsuleException("this capsule was written by a newer version — use that version");
            }
            return doc.RootElement.Deserialize<Manifest>(Json)!;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new CapsuleException("capsule.json is damaged — restore the capsule from your second copy");
        }
    }

    private void ClearPendingMarkers()
    {
        foreach (var marker in Manifest.Imports.Select(i => In($"originals/{i.Id}/{PendingMarker}")).Where(File.Exists))
        {
            File.Delete(marker);
        }
    }

    private int DataGeneration()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(In("data/index.json")));
            return doc.RootElement.GetProperty("generation").GetInt32();
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return -1;
        }
    }

    /// <summary>Removes stored attachments no chat refers to. Does nothing unless the chats are complete.</summary>
    internal bool RemoveUnreferencedMedia()
    {
        if (DataGeneration() != Manifest.Generation || Checksums.ReferencedMedia(Root) is not { } used || !Directory.Exists(In("media")))
        {
            return false;
        }
        var removed = false;
        foreach (var file in Directory.GetFiles(In("media"), "*", SearchOption.AllDirectories))
        {
            var hash = Path.GetFileNameWithoutExtension(file);
            if (hash.Length == 64 && hash.All(char.IsAsciiHexDigitLower)
                && !used.Contains(Path.GetRelativePath(Root, file).Replace(Path.DirectorySeparatorChar, '/')))
            {
                File.Delete(file);
                removed = true;
            }
        }
        return removed;
    }

    private void Recover()
    {
        // an import or reread was cut off, before or after its commit
        var interrupted = Directory.Exists(In(".staging")) || Directory.Exists(In("data.old"));
        if (Directory.Exists(In("data.old")))
        {
            if (DataGeneration() == Manifest.Generation)
            {
                Directory.Delete(In("data.old"), recursive: true);
            }
            else
            {
                if (Directory.Exists(In("data")))
                {
                    Directory.Delete(In("data"), recursive: true);
                }
                Directory.Move(In("data.old"), In("data"));
            }
        }
        CreatePrivateDirectory(In("originals"));
        CreatePrivateDirectory(In("media"));
        foreach (var directory in Directory.GetDirectories(In("originals")))
        {
            if (!Manifest.Imports.Any(i => i.Id == Path.GetFileName(directory))
                && File.Exists(Path.Combine(directory, PendingMarker)))
            {
                Directory.Delete(directory, recursive: true); // an import that never committed
            }
        }
        ClearPendingMarkers();
        if (Directory.Exists(In("app")))
        {
            foreach (var part in Directory.GetFiles(In("app"), "*.part"))
            {
                File.Delete(part); // adding a kit was cut off
            }
        }

        // completes an interrupted creation; never invents data for a capsule that had some
        if (Manifest.Generation == 0 && !File.Exists(In("data/index.json")))
        {
            CreatePrivateDirectory(In("data"));
            AtomicFile.Write(In("data/index.json"),
                JsonSerializer.Serialize(new { formatVersion = FormatVersion, generation = 0, chats = Array.Empty<object>() }, Json));
        }
        if (Manifest.Generation == 0 && !File.Exists(In("FORMAT.md")))
        {
            WriteFormatDescription();
        }
        var removed = interrupted && RemoveUnreferencedMedia();
        // A list that is merely out of date is rewritten. A missing or unreadable one is damage for `check` to
        // report: writing a new one would accept whatever is on disk. Only a new capsule gets its first list.
        var listed = Checksums.Generation(Root);
        var outdated = File.Exists(In(Checksums.FileName))
            ? listed >= 0 && (removed || listed != Manifest.Generation)
            : Manifest.Generation == 0;
        if (outdated)
        {
            RefreshChecksums();
        }
        // last: while it exists, a repeated recovery still knows there is something to clean up
        if (Directory.Exists(In(".staging")))
        {
            Directory.Delete(In(".staging"), recursive: true);
        }
    }
}
