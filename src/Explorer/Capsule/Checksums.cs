using System.Security.Cryptography;
using System.Text;

namespace FacebookArchive.Capsule;

public sealed record CheckResult(IReadOnlyList<string> Damaged, IReadOnlyList<string> Missing, IReadOnlyList<string> Unexpected)
{
    public bool Ok => Damaged.Count == 0 && Missing.Count == 0 && Unexpected.Count == 0;
}

/// <summary>checksums.sha256: "&lt;sha256&gt;  &lt;path&gt;" per file, readable by `shasum -c`.</summary>
public static class Checksums
{
    public const string FileName = "checksums.sha256";
    private const string GenerationPrefix = "# generation ";

    public static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>Lists every file; a hash in <paramref name="known"/> is taken as is, even if the file is gone or changed.</summary>
    public static void Write(string root, int generation, IReadOnlyDictionary<string, string> known)
    {
        var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (path, hash) in known)
        {
            entries[path] = hash;
        }
        foreach (var path in Files(root))
        {
            if (!entries.ContainsKey(path))
            {
                entries[path] = HashFile(Path.Combine(root, path));
            }
        }
        var text = new StringBuilder().Append(GenerationPrefix).Append(generation).Append('\n');
        foreach (var (path, hash) in entries)
        {
            text.Append(hash).Append("  ").Append(path).Append('\n');
        }
        AtomicFile.Write(Path.Combine(root, FileName), text.ToString());
    }

    public static IReadOnlyDictionary<string, string> Read(string root)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        var file = Path.Combine(root, FileName);
        if (File.Exists(file))
        {
            foreach (var line in File.ReadLines(file))
            {
                if (line.Length > 66 && line[0] != '#')
                {
                    entries[line[66..]] = line[..64];
                }
            }
        }
        return entries;
    }

    public static int Generation(string root)
    {
        var file = Path.Combine(root, FileName);
        var first = File.Exists(file) ? File.ReadLines(file).FirstOrDefault() : null;
        return first?.StartsWith(GenerationPrefix, StringComparison.Ordinal) == true
            && int.TryParse(first[GenerationPrefix.Length..], out var n) ? n : -1;
    }

    public static CheckResult Check(string root)
    {
        if (!File.Exists(Path.Combine(root, FileName)))
        {
            return new([], [FileName], []);
        }
        var expected = Read(root);
        var damaged = new List<string>();
        var unexpected = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in Files(root))
        {
            if (!expected.TryGetValue(path, out var hash))
            {
                unexpected.Add(path);
                continue;
            }
            seen.Add(path);
            try
            {
                if (HashFile(Path.Combine(root, path)) != hash)
                {
                    damaged.Add(path);
                }
            }
            catch (IOException)
            {
                damaged.Add(path);
            }
        }
        return new(
            [.. damaged.Order(StringComparer.Ordinal)],
            [.. expected.Keys.Where(p => !seen.Contains(p)).Order(StringComparer.Ordinal)],
            [.. unexpected.Order(StringComparer.Ordinal)]);
    }

    /// <summary>The capsule's files without scratch and operating-system litter.</summary>
    private static IEnumerable<string> Files(string root)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None, IgnoreInaccessible = false };
        return Directory.EnumerateFiles(root, "*", options)
            .Select(f => Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(p => p is not (".lock" or FileName or "capsule.json.tmp" or FileName + ".tmp")
                && !p.StartsWith(".staging/", StringComparison.Ordinal)
                && !p.StartsWith("data.old/", StringComparison.Ordinal)
                && Path.GetFileName(p) is not (".DS_Store" or "Thumbs.db"));
    }
}

internal static class AtomicFile
{
    public static void Write(string path, string text)
    {
        var temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write))
        {
            stream.Write(Encoding.UTF8.GetBytes(text));
            stream.Flush(flushToDisk: true);
        }
        File.Move(temporary, path, overwrite: true);
    }
}
