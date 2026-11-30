using System.Security.Cryptography;
using FacebookArchive.Import;

namespace FacebookArchive.Capsule;

public sealed record ImportResult(bool AlreadyPresent, ImportReport Report);

/// <summary>
/// Adds downloads to the capsule. An import copies the files unchanged into originals/ and then rebuilds data/ and
/// media/ from every original, so merging is deterministic and a better reader can redo it at any time.
/// </summary>
public sealed partial class Importer(CapsuleStore store, Func<string, long>? freeBytes = null)
{
    private const long SpareBytes = 500L * 1024 * 1024;

    private readonly Func<string, long> _freeBytes = freeBytes ?? (path => new DriveInfo(path).AvailableFreeSpace);

    /// <summary>Expanded: what the input holds once opened, which can be far more than the size of a ZIP.</summary>
    private sealed record Input(bool IsZip, int Skipped, List<(string Relative, string Source, long Bytes, string Sha256)> Files, long Expanded);

    private string In(string relative) => Path.Combine(store.Root, relative);

    public ImportResult Import(IReadOnlyList<string> paths)
    {
        var known = store.Manifest.Imports.SelectMany(i => i.Files).Select(f => f.Sha256).ToHashSet(StringComparer.Ordinal);
        var inputs = paths
            .Select((path, index) => Inspect(path, index + 1))
            .Where(input => !input.Files.All(f => known.Contains(f.Sha256)))
            .DistinctBy(ContentOf) // "file.zip" and "file (1).zip": keeping both would only waste space
            .ToList();
        if (inputs.Count == 0)
        {
            return new(true, ReadReport(store.Root));
        }

        // the copies of the originals, plus the media and data made from them
        var needed = inputs.Sum(i => i.Files.Sum(f => f.Bytes)) + inputs.Sum(i => i.Expanded) + SpareBytes;
        if (_freeBytes(store.Root) < needed)
        {
            throw new CapsuleException($"not enough free space: about {needed / (1024 * 1024)} MB are needed");
        }

        var number = store.Manifest.Imports.Count + 1;
        string id;
        do
        {
            id = $"{number++:D4}-{inputs[0].Files[0].Sha256[..8]}";
        }
        while (Directory.Exists(In($"originals/{id}")));

        var added = false;
        var before = store.Manifest.Generation;
        try
        {
            var files = CopyOriginals(id, inputs);
            added = true;
            var entry = new ImportEntry(id, DateTimeOffset.UtcNow, files, inputs.Sum(i => i.Skipped));
            var report = Rebuild(store.Manifest with { Imports = [.. store.Manifest.Imports, entry] });
            DeleteStaging();
            return new(false, report);
        }
        catch
        {
            // not committed: take the new original out again (after a crash, recovery does this)
            if (added && store.Manifest.Imports.All(i => i.Id != id))
            {
                Directory.Delete(In($"originals/{id}"), recursive: true);
            }
            // after the commit, .staging stays: it tells the next open to finish the clean-up
            if (store.Manifest.Generation == before)
            {
                DeleteStaging();
            }
            throw;
        }
    }

    /// <summary>Re-reads every original, e.g. with a newer version of this program.</summary>
    public ImportReport Rebuild()
    {
        var before = store.Manifest.Generation;
        try
        {
            var report = Rebuild(store.Manifest);
            DeleteStaging();
            return report;
        }
        catch
        {
            if (store.Manifest.Generation == before)
            {
                DeleteStaging();
            }
            throw;
        }
    }

    public static ImportReport ReadReport(string root)
    {
        var file = Path.Combine(root, "data", "report.json");
        return File.Exists(file)
            ? System.Text.Json.JsonSerializer.Deserialize<ImportReport>(File.ReadAllText(file), CapsuleStore.Json)!
            : new(0, 0, new Dictionary<int, int>(), null, null, 0, 0, 0, 0, 0, 0,
                new Dictionary<string, int>(), new Dictionary<string, int>(), 0, 0, []);
    }

    /// <summary>What an input holds. A ZIP's own name does not matter; the paths inside a folder do.</summary>
    private static string ContentOf(Input input) => string.Join('\n', input.Files
        .Select(f => input.IsZip ? f.Sha256 : $"{f.Relative}\0{f.Sha256}")
        .Order(StringComparer.Ordinal));

    /// <summary>Checks one input completely before anything is written.</summary>
    private Input Inspect(string path, int number)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var isFolder = Directory.Exists(full);
        if (!isFolder && !(File.Exists(full) && full.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
        {
            throw new CapsuleException($"input {number} is not a ZIP file or a folder");
        }
        if (FolderPaths.Contains(store.Root, full) || (isFolder && FolderPaths.Contains(full, store.Root)))
        {
            throw new CapsuleException($"input {number} and the capsule must not contain each other");
        }
        if (isFolder && Directory.EnumerateFiles(full).Any(f => f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
        {
            throw new CapsuleException($"input {number} is a folder with ZIP files — give the ZIP files themselves");
        }

        try
        {
            using var set = DownloadSet.Open([full]);
            if (isFolder && !LooksLikeADownload(full, set))
            {
                throw new CapsuleException(
                    $"input {number} is a folder that does not look like a Facebook download — give the ZIP files or the unpacked download itself");
            }
            set.Verify();
            var files = isFolder
                ? set.Entries.Select(e => (e.Path, Path.Combine(full, e.Path))).ToList()
                : [(Path.GetFileName(full), full)];
            if (files.Count == 0 || set.Entries.Count == 0)
            {
                throw new CapsuleException($"input {number} is empty");
            }
            return new Input(!isFolder, isFolder ? set.SkippedEntries : 0,
                [.. files.Select(f => (f.Item1, f.Item2, new FileInfo(f.Item2).Length, Checksums.HashFile(f.Item2)))],
                set.Entries.Sum(e => e.Length));
        }
        catch (InvalidDataException)
        {
            throw new CapsuleException($"input {number} is damaged or incomplete — download it again");
        }
    }

    /// <summary>
    /// An import is permanent, so a folder must clearly be a download — not Documents or Downloads picked by
    /// mistake. Meta's folders must sit at its top, or one level down if that is all the folder holds.
    /// </summary>
    private static bool LooksLikeADownload(string folder, DownloadSet set)
    {
        var top = Directory.EnumerateFileSystemEntries(folder)
            .Where(e => !Checksums.IsLitter(e) && !Path.GetFileName(e).StartsWith('.'))
            .ToList();
        var wrapper = top is [var only] && Directory.Exists(only) ? Path.GetFileName(only) + "/" : "";
        return set.Entries.Any(e =>
        {
            var path = wrapper.Length > 0 && e.Path.StartsWith(wrapper, StringComparison.Ordinal) ? e.Path[wrapper.Length..] : e.Path;
            return MetaFolder().IsMatch(path)
                || (!path.Contains('/') && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && IsChatFile(e));
        });
    }

    private static bool IsChatFile(Entry entry)
    {
        using var doc = Json.Parse(entry);
        return doc is not null
            && doc.RootElement.Get("messages") is { ValueKind: System.Text.Json.JsonValueKind.Array }
            && (doc.RootElement.Get("participants") is not null || doc.RootElement.Get("threadName") is not null);
    }

    [System.Text.RegularExpressions.GeneratedRegex(
        "^(your_facebook_activity|personal_information|messages/(inbox|archived_threads|filtered_threads|message_requests|e2ee_cutover|legacy_threads))/")]
    private static partial System.Text.RegularExpressions.Regex MetaFolder();

    private List<OriginalFile> CopyOriginals(string id, List<Input> inputs)
    {
        var staging = In(".staging/original");
        CapsuleStore.CreatePrivateDirectory(In(".staging"));
        CapsuleStore.CreatePrivateDirectory(staging);
        File.WriteAllText(Path.Combine(staging, CapsuleStore.PendingMarker), "");

        var files = new List<OriginalFile>();
        for (var k = 0; k < inputs.Count; k++)
        {
            foreach (var (relative, source, bytes, sha) in inputs[k].Files)
            {
                var inside = $"{(inputs[k].IsZip ? "zip" : "dir")}/{k}/{relative}";
                var target = Path.Combine(staging, inside);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(source, target);
                AtomicFile.Sync(target);
                if (Checksums.HashFile(target) != sha)
                {
                    throw new CapsuleException("a file changed or was damaged while copying — try again");
                }
                files.Add(new OriginalFile($"originals/{id}/{inside}", bytes, sha));
            }
        }
        Directory.Move(staging, In($"originals/{id}"));
        return files;
    }

    private ImportReport Rebuild(Manifest manifest)
    {
        VerifyOriginals(manifest);
        var sets = new List<DownloadSet>();
        var newMedia = new List<string>();
        var generation = manifest.Generation + 1;
        try
        {
            var counts = new ImportCounts();
            var chats = new List<List<Chat>>();
            var parts = new List<List<(DownloadSet Set, List<Chat> Chats)>>();
            var summaries = new List<ImportSummary>();
            string? owner = null;
            var ownPictures = new List<(DownloadSet Set, string Ref, long Created)>();
            foreach (var import in manifest.Imports)
            {
                counts.SkippedEntries += import.SkippedEntries;
                var read = new List<(DownloadSet, List<Chat>)>();
                // each ZIP or folder is read on its own: two downloads given together share their file names
                foreach (var set in OpenParts(import.Id))
                {
                    sets.Add(set);
                    counts.SkippedEntries += set.SkippedEntries;
                    owner = RegularReader.ReadOwnerName(set) ?? owner;
                    ownPictures.AddRange(RegularReader.ReadOwnerPictures(set).Select(p => (set, p.Ref, p.Created)));
                    read.Add((set, [.. RegularReader.Read(set, counts), .. E2eeReader.Read(set, counts)]));
                }
                parts.Add(read);
                summaries.Add(Summarise(import.Id, read));
            }

            // attachments: the part that names the file first, then its import, then the others newest first
            var stored = new Dictionary<Entry, (string Path, long Bytes)>(ReferenceEqualityComparer.Instance);
            var newestFirst = sets.AsEnumerable().Reverse().ToList();
            foreach (var import in parts)
            {
                var resolved = new List<Chat>();
                foreach (var (set, read) in import)
                {
                    List<DownloadSet> search = [set, .. import.Select(p => p.Set), .. newestFirst];
                    search = [.. search.Distinct()];
                    resolved.AddRange(read.Select(c => Resolve(c, search, stored, newMedia)));
                }
                chats.Add(resolved);
            }

            // the newest profile picture whose file is really in a download
            string? ownerPicture = null;
            foreach (var (set, reference, _) in ownPictures.OrderByDescending(p => p.Created))
            {
                List<DownloadSet> search = [set, .. newestFirst];
                if (search.Select(s => s.Find(reference)).FirstOrDefault(e => e is not null) is { } entry)
                {
                    ownerPicture = stored.TryGetValue(entry, out var placed) ? placed.Path : (stored[entry] = Store(entry, newMedia)).Path;
                    break;
                }
            }

            var merged = Merger.Merge([.. chats]);
            var staged = In(".staging/data");
            CapsuleStore.CreatePrivateDirectory(In(".staging"));
            var report = DataWriter.Write(staged, generation, owner, ownerPicture, merged, counts, summaries);
            store.Commit(manifest with { Generation = generation }, staged);

            if (store.RemoveUnreferencedMedia())
            {
                store.RefreshChecksums();
            }
            return report;
        }
        finally
        {
            sets.ForEach(s => s.Dispose());
            // once capsule.json names this generation, its media must stay, even if a later step failed
            if (store.Manifest.Generation < generation)
            {
                newMedia.ForEach(File.Delete);
            }
        }
    }

    /// <summary>Rebuilding from a damaged original would silently lose messages, so refuse.</summary>
    private void VerifyOriginals(Manifest manifest)
    {
        var bad = manifest.Imports
            .SelectMany(i => i.Files)
            .Count(f => !File.Exists(In(f.Path)) || Checksums.HashFile(In(f.Path)) != f.Sha256);
        // a new import's files are not committed yet but are verified the same way
        if (bad > 0)
        {
            throw new CapsuleException($"{bad} original file(s) are missing or damaged — restore them from your second copy");
        }
    }

    private IEnumerable<DownloadSet> OpenParts(string id)
    {
        var parts = new List<(int Number, string Path)>();
        foreach (var kind in new[] { "zip", "dir" })
        {
            var folder = In($"originals/{id}/{kind}");
            if (!Directory.Exists(folder))
            {
                continue;
            }
            foreach (var numbered in Directory.GetDirectories(folder))
            {
                var number = int.Parse(Path.GetFileName(numbered), System.Globalization.CultureInfo.InvariantCulture);
                var files = kind == "zip" ? Directory.GetFiles(numbered).Where(f => !Checksums.IsLitter(f)) : [numbered];
                parts.AddRange(files.Select(f => (number, f)));
            }
        }
        return parts.OrderBy(p => p.Number).Select(p => DownloadSet.Open([p.Path]));
    }

    private static ImportSummary Summarise(string id, List<(DownloadSet Set, List<Chat> Chats)> parts)
    {
        var chats = parts.SelectMany(p => p.Chats).ToList();
        var regular = chats.Any(c => c.Source == SourceKind.Regular);
        var encrypted = chats.Any(c => c.Source == SourceKind.E2ee);
        var kind = (regular, encrypted) switch
        {
            (true, true) => "mixed",
            (true, false) => "regular",
            (false, true) => "e2ee",
            _ => parts.Any(p => RegularReader.IsHtmlDownload(p.Set)) ? "html" : "unread",
        };
        var messages = chats.SelectMany(c => c.Messages).ToList();
        var (first, last) = DataWriter.Range(messages);
        var distinct = chats.Select(c => c.Key ?? c.Title).Distinct(StringComparer.Ordinal).Count();
        return new(id, kind, distinct, messages.Count, first, last);
    }

    private Chat Resolve(Chat chat, List<DownloadSet> search, Dictionary<Entry, (string, long)> stored, List<string> newMedia)
    {
        Attachment Place(Attachment attachment)
        {
            var entry = search.Select(s => s.Find(attachment.Ref, chat.BaseDir)).FirstOrDefault(e => e is not null);
            if (entry is null)
            {
                return attachment;
            }
            if (!stored.TryGetValue(entry, out var placed))
            {
                stored[entry] = placed = Store(entry, newMedia);
            }
            return attachment with { MediaPath = placed.Item1, Bytes = placed.Item2 };
        }

        return chat with
        {
            Messages = [.. chat.Messages.Select(m =>
                m.Attachments.Count == 0 ? m : m with { Attachments = [.. m.Attachments.Select(Place)] })],
        };
    }

    /// <summary>Writes an attachment under its SHA-256; the entry name only supplies a harmless extension.</summary>
    private (string, long) Store(Entry entry, List<string> newMedia)
    {
        CapsuleStore.CreatePrivateDirectory(In(".staging"));
        var temporary = In(".staging/media.tmp");
        long bytes;
        using (var source = entry.Open())
        using (var target = File.Create(temporary))
        {
            source.CopyTo(target);
            target.Flush(flushToDisk: true);
            bytes = target.Length;
        }
        var hash = Checksums.HashFile(temporary);
        var extension = Path.GetExtension(entry.Path).ToLowerInvariant();
        if (extension.Length is < 2 or > 9 || !extension[1..].All(char.IsAsciiLetterOrDigit))
        {
            extension = "";
        }
        var relative = $"media/{hash[..2]}/{hash}{extension}";
        var path = In(relative);
        if (!File.Exists(path))
        {
            CapsuleStore.CreatePrivateDirectory(Path.GetDirectoryName(path)!);
            File.Move(temporary, path);
            newMedia.Add(path);
        }
        else if (Checksums.HashFile(path) != hash)
        {
            File.Move(temporary, path, overwrite: true);
        }
        return (relative, bytes);
    }

    private void DeleteStaging()
    {
        if (Directory.Exists(In(".staging")))
        {
            Directory.Delete(In(".staging"), recursive: true);
        }
    }
}
