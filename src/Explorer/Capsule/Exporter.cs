namespace FacebookArchive.Capsule;

/// <summary>A complete, verified copy of the capsule, e.g. for a second disk.</summary>
public static class Exporter
{
    public static CheckResult Export(CapsuleStore store, string target, Func<string, long>? freeBytes = null)
    {
        target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        var partial = target + ".partial";
        if (Contains(store.Root, target) || Contains(target, store.Root))
        {
            throw new CapsuleException("the copy and the capsule must not contain each other");
        }
        if (File.Exists(target) || (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any()))
        {
            throw new CapsuleException($"the target is not empty: {target}");
        }
        if (Directory.Exists(partial) || File.Exists(partial))
        {
            throw new CapsuleException($"remove the leftover of an earlier copy first: {partial}");
        }
        // damage must never travel to the second disk and replace a good copy
        if (!Checksums.Check(store.Root).Ok)
        {
            throw new CapsuleException("the capsule does not pass its check — run 'check' first");
        }

        var files = Checksums.Read(store.Root).Keys.Append(Checksums.FileName).Append("capsule.json").Distinct().ToList();
        var needed = files.Sum(f => new FileInfo(Path.Combine(store.Root, f)).Length) + 100L * 1024 * 1024;
        var parent = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(parent);
        var free = freeBytes ?? (path => new DriveInfo(path).AvailableFreeSpace);
        if (free(parent) < needed)
        {
            throw new CapsuleException($"not enough free space: about {needed / (1024 * 1024)} MB are needed");
        }

        CapsuleStore.CreatePrivateDirectory(partial);
        try
        {
            foreach (var file in files)
            {
                var destination = Path.Combine(partial, file);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(Path.Combine(store.Root, file), destination);
            }
            var result = Checksums.Check(partial);
            if (result.Ok)
            {
                if (Directory.Exists(target))
                {
                    Directory.Delete(target); // empty, checked above
                }
                Directory.Move(partial, target);
            }
            return result;
        }
        finally
        {
            if (Directory.Exists(partial))
            {
                Directory.Delete(partial, recursive: true);
            }
        }
    }

    private static bool Contains(string folder, string path) =>
        path == folder || path.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal);
}
