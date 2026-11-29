using System.Text.RegularExpressions;

namespace FacebookArchive.Capsule;

/// <summary>
/// The capsule kit of a release: this program's source, copies of its dependencies, builds for every platform and
/// instructions. Kept in app/ so the capsule can be read when nothing on the internet is left. The program does not
/// download it; the user does, together with the release's checksum list.
/// </summary>
public static partial class Kit
{
    public const string SumsFile = "SHA256SUMS";
    private const long SpareBytes = 100L * 1024 * 1024;

    private const string Instructions = """
        This folder holds the "capsule kit" of Archive Explorer: the program that reads this capsule.

        Unzip the newest ZIP file here.
          builds/<your system>/   ready-made programs; try these first
          REBUILD.md              how to build it again without the internet, from source/ and the copied dependencies

        If no program runs any more: the chats are plain JSON, described in ../FORMAT.md.
        """;

    [GeneratedRegex(@"^facebook-archive-explorer-[0-9A-Za-z.\-]{1,64}-capsule-kit\.zip$")]
    private static partial Regex KitName();

    /// <summary>The kits in a capsule, oldest name first.</summary>
    public static IReadOnlyList<string> In(string root)
    {
        var folder = Path.Combine(root, "app");
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder).Select(f => Path.GetFileName(f)).Where(n => KitName().IsMatch(n)).Order(StringComparer.Ordinal)]
            : [];
    }

    /// <summary>
    /// Adds a kit after comparing it with the checksum list next to it, which finds a damaged or cut-off download
    /// (it cannot prove who made the files). False if that very kit is already there, intact.
    /// </summary>
    public static bool Add(CapsuleStore store, string kit, Func<string, long>? freeBytes = null)
    {
        kit = Path.GetFullPath(kit);
        var name = Path.GetFileName(kit);
        if (!File.Exists(kit) || !KitName().IsMatch(name))
        {
            throw new CapsuleException("this is not a capsule kit — it is the file ending in -capsule-kit.zip of a release");
        }
        var expected = ListedHash(Path.Combine(Path.GetDirectoryName(kit)!, SumsFile), name);
        if (Checksums.HashFile(kit) != expected)
        {
            throw new CapsuleException("the kit does not match SHA256SUMS — download both again");
        }
        if (!File.Exists(Path.Combine(store.Root, Checksums.FileName)))
        {
            throw new CapsuleException("the capsule has no checksum list — run 'check' first");
        }

        var relative = $"app/{name}";
        var target = Path.Combine(store.Root, "app", name);
        if (File.Exists(target) && Checksums.HashFile(target) == expected)
        {
            WriteInstructions(store.Root);
            Checksums.Set(store.Root, relative); // an interrupted earlier add may not have listed it
            return false;
        }
        var free = freeBytes ?? (path => new DriveInfo(path).AvailableFreeSpace);
        var needed = new FileInfo(kit).Length + SpareBytes;
        if (free(store.Root) < needed)
        {
            throw new CapsuleException($"not enough free space: about {needed / (1024 * 1024)} MB are needed");
        }

        CapsuleStore.CreatePrivateDirectory(Path.Combine(store.Root, "app"));
        var part = target + ".part";
        try
        {
            File.Copy(kit, part, overwrite: true);
            if (Checksums.HashFile(part) != expected)
            {
                throw new CapsuleException("the kit changed or was damaged while copying — try again");
            }
            File.Move(part, target, overwrite: true);
        }
        finally
        {
            File.Delete(part);
        }
        WriteInstructions(store.Root);
        Checksums.Set(store.Root, relative);
        return true;
    }

    private static void WriteInstructions(string root)
    {
        AtomicFile.Write(Path.Combine(root, "app", "README.txt"), Instructions + "\n");
        Checksums.Set(root, "app/README.txt");
    }

    private static string ListedHash(string sums, string name)
    {
        if (!File.Exists(sums))
        {
            throw new CapsuleException($"put the release's {SumsFile} file into the same folder as the kit");
        }
        foreach (var line in File.ReadLines(sums))
        {
            // "<sha256>  <name>", or "<sha256> *<name>"
            if (line.Length > 66 && line[66..].Trim() == name)
            {
                return line[..64].ToLowerInvariant();
            }
        }
        throw new CapsuleException($"{SumsFile} does not list this kit — take both files from the same release");
    }
}
