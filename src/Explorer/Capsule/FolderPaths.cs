namespace FacebookArchive.Capsule;

/// <summary>"Is this inside that?" however the path is written: links are followed and letter case is ignored.</summary>
internal static class FolderPaths
{
    public static bool Contains(string folder, string path)
    {
        var outer = Path.TrimEndingDirectorySeparator(Real(folder));
        var inner = Path.TrimEndingDirectorySeparator(Real(path));
        // ignoring case also on case-sensitive disks only ever refuses too much
        return inner.Equals(outer, StringComparison.OrdinalIgnoreCase)
            || inner.StartsWith(outer + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static string Real(string path, int depth = 0)
    {
        var full = Path.GetFullPath(path);
        if (depth > 32)
        {
            return full;
        }
        var current = Path.GetPathRoot(full)!;
        foreach (var part in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var next = Path.Combine(current, part);
            if (new FileInfo(next).LinkTarget is { } target)
            {
                next = Real(Path.IsPathRooted(target) ? target : Path.Combine(current, target), depth + 1);
            }
            current = next;
        }
        return current;
    }
}
