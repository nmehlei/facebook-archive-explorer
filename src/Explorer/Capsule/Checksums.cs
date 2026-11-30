using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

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
            // originals are listed only as the manifest records them: anything else stays "unexpected"
            if (!entries.ContainsKey(path) && !IsLitter(path) && !path.StartsWith("originals/", StringComparison.Ordinal))
            {
                entries[path] = HashFile(Path.Combine(root, path));
            }
        }
        Save(root, generation, entries);
    }

    /// <summary>Records one file the program changed itself. Every other hash stays, so damage stays visible.</summary>
    public static void Set(string root, string relativePath)
    {
        if (!File.Exists(Path.Combine(root, FileName)))
        {
            return; // a missing list stays missing until an import writes a complete one
        }
        var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (path, hash) in Read(root))
        {
            entries[path] = hash;
        }
        entries[relativePath] = HashFile(Path.Combine(root, relativePath));
        Save(root, Generation(root), entries);
    }

    private static void Save(string root, int generation, SortedDictionary<string, string> entries)
    {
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
                if (!IsLitter(path))
                {
                    unexpected.Add(path);
                }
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
        // a list rewritten after a failure must not hide that the chats refer to a file that is gone
        var gone = (ReferencedMedia(root) ?? []).Where(p => !File.Exists(Path.Combine(root, p)));
        return new(
            [.. damaged.Order(StringComparer.Ordinal)],
            [.. expected.Keys.Where(p => !seen.Contains(p)).Union(gone).Order(StringComparer.Ordinal)],
            [.. unexpected.Order(StringComparer.Ordinal)]);
    }

    /// <summary>Every mediaPath the chats mention, or null if the chats cannot be read completely.</summary>
    internal static HashSet<string>? ReferencedMedia(string root)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        var chats = Path.Combine(root, "data", "chats");
        if (!Directory.Exists(chats))
        {
            return used;
        }
        try
        {
            using (var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "data", "index.json"))))
            {
                if (index.RootElement.TryGetProperty("ownerPicture", out var picture) && picture.ValueKind == JsonValueKind.String)
                {
                    used.Add(picture.GetString()!);
                }
            }
            foreach (var file in Directory.EnumerateFiles(chats, "*.json").Where(f => !IsLitter(f)))
            {
                using var stream = File.OpenRead(file);
                using var chat = JsonDocument.Parse(stream);
                foreach (var message in chat.RootElement.GetProperty("messages").EnumerateArray())
                {
                    foreach (var attachment in message.GetProperty("attachments").EnumerateArray())
                    {
                        if (attachment.TryGetProperty("mediaPath", out var path))
                        {
                            used.Add(path.GetString()!);
                        }
                    }
                }
            }
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
        return used;
    }

    /// <summary>Files the operating system drops anywhere. Ignored unless a download brought them along.</summary>
    internal static bool IsLitter(string path)
    {
        var name = Path.GetFileName(path);
        return name is ".DS_Store" or "Thumbs.db" || name.StartsWith("._", StringComparison.Ordinal);
    }

    /// <summary>The capsule's files without scratch files.</summary>
    private static IEnumerable<string> Files(string root)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None, IgnoreInaccessible = false };
        return Directory.EnumerateFiles(root, "*", options)
            .Select(f => Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(p => p is not (".lock" or FileName or "capsule.json.tmp" or "guide.json.tmp" or FileName + ".tmp")
                && !p.StartsWith(".staging/", StringComparison.Ordinal)
                && !p.StartsWith("data.old/", StringComparison.Ordinal));
    }
}

internal static class AtomicFile
{
    /// <summary>Makes a file that was just written reach the disk, so a record that names it is never ahead of it.</summary>
    public static void Sync(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite);
        stream.Flush(flushToDisk: true);
    }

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
