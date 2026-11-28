using System.IO.Compression;

namespace FacebookArchive.Import;

/// <summary>One file of a download. <see cref="Path"/> uses '/' and is only ever a lookup key, never a write target.</summary>
public sealed record Entry(string Path, long Length, Func<Stream> Open, uint? Crc32 = null);

/// <summary>
/// ZIP parts and unpacked folders of one download seen as a single read-only tree. ZIPs are untrusted: they are
/// read in place, entries with hostile names and symlinks are skipped and counted. Reading is single-threaded.
/// </summary>
public sealed class DownloadSet : IDisposable
{
    private const int MaxEntries = 500_000;

    private readonly List<ZipArchive> _archives = [];
    private readonly Dictionary<string, Entry> _byPath = new(StringComparer.Ordinal);
    private ILookup<string, Entry> _byName = null!;

    public IReadOnlyList<Entry> Entries { get; private set; } = [];
    public int SkippedEntries { get; private set; }

    public static DownloadSet Open(IReadOnlyList<string> paths)
    {
        var set = new DownloadSet();
        try
        {
            foreach (var path in paths)
            {
                if (Directory.Exists(path))
                {
                    set.AddFolder(new DirectoryInfo(path), "");
                }
                else
                {
                    set.AddZip(path);
                }
                if (set._byPath.Count > MaxEntries)
                {
                    throw new InvalidDataException("too many files in the download");
                }
            }
        }
        catch
        {
            set.Dispose();
            throw;
        }
        set.Entries = [.. set._byPath.Values.OrderBy(e => e.Path, StringComparer.Ordinal)];
        set._byName = set.Entries.ToLookup(e => NameOf(e.Path), StringComparer.Ordinal);
        return set;
    }

    public Entry? Find(string reference, string baseDir = "")
    {
        while (reference.StartsWith("./", StringComparison.Ordinal))
        {
            reference = reference[2..];
        }
        if (!IsSafe(reference) || Attachment.IsRemote(reference))
        {
            return null;
        }
        if (baseDir.Length > 0 && _byPath.TryGetValue($"{baseDir}/{reference}", out var own))
        {
            return own;
        }
        if (_byPath.TryGetValue(reference, out var exact))
        {
            return exact;
        }
        // a wrapper folder around the whole download: accept a unique suffix, never guess between different files
        var matches = _byName[NameOf(reference)].Where(e => e.Path.EndsWith("/" + reference, StringComparison.Ordinal)).ToList();
        return matches.Count > 0 && matches.All(m => m.Length == matches[0].Length) ? matches[0] : null;
    }

    /// <summary>Reads every ZIP entry: the runtime does not check CRCs, and a damaged download must be noticed now.</summary>
    public void Verify()
    {
        var buffer = new byte[81920];
        foreach (var entry in Entries.Where(e => e.Crc32 is not null))
        {
            using var stream = entry.Open();
            var crc = uint.MaxValue;
            long length = 0;
            int read;
            while ((read = stream.Read(buffer)) > 0)
            {
                length += read;
                foreach (var b in buffer.AsSpan(0, read))
                {
                    crc = CrcTable[(byte)(crc ^ b)] ^ (crc >> 8);
                }
            }
            if (length != entry.Length || ~crc != entry.Crc32)
            {
                throw new InvalidDataException("a file inside the ZIP is damaged");
            }
        }
    }

    private static readonly uint[] CrcTable = [.. Enumerable.Range(0, 256).Select(i =>
    {
        var c = (uint)i;
        for (var bit = 0; bit < 8; bit++)
        {
            c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        }
        return c;
    })];

    public void Dispose()
    {
        foreach (var archive in _archives)
        {
            archive.Dispose();
        }
        _archives.Clear();
    }

    private static string NameOf(string path) => path[(path.LastIndexOf('/') + 1)..];

    private static bool IsSafe(string path) =>
        path.Length > 0
        && !path.StartsWith('/')
        && path.AsSpan().IndexOfAny('\0', '\n', '\r') < 0
        && !(path.Length > 1 && path[1] == ':')
        && !path.Split('/').Contains("..");

    private void Add(string path, long length, Func<Stream> open, uint? crc = null)
    {
        if (!IsSafe(path))
        {
            SkippedEntries++;
            return;
        }
        _byPath.TryAdd(path, new Entry(path, length, open, crc));
    }

    private void AddZip(string path)
    {
        var archive = ZipFile.OpenRead(path); // throws InvalidDataException for a truncated or corrupt file
        _archives.Add(archive);
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            if (!name.EndsWith('/'))
            {
                // ZipArchive itself refuses to yield more than the declared length, so zip bombs are bounded by it
                Add(name, entry.Length, entry.Open, entry.Crc32);
            }
        }
    }

    private void AddFolder(DirectoryInfo folder, string prefix)
    {
        foreach (var item in folder.EnumerateFileSystemInfos())
        {
            if (item.LinkTarget is not null)
            {
                SkippedEntries++;
            }
            else if (item is DirectoryInfo directory)
            {
                AddFolder(directory, $"{prefix}{item.Name}/");
            }
            else
            {
                var file = (FileInfo)item;
                Add(prefix + file.Name, file.Length, file.OpenRead);
            }
        }
    }
}
