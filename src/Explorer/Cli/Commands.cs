using System.Globalization;
using System.Text.RegularExpressions;
using FacebookArchive.Capsule;
using FacebookArchive.Import;

namespace FacebookArchive.Cli;

/// <summary>The commands. Output holds counts, masked paths and the folders the user typed — nothing from the data.</summary>
internal static partial class Commands
{
    private const string Unverified =
        "note: reading the regular download has been tried with one real download (without reactions, videos or GIFs);\n" +
        "      the encrypted-chats download is untested. Your downloads are kept, so 'reread' can redo the reading later.";

    private const string Unencrypted =
        "note: the capsule is not encrypted. Keep it on an encrypted disk and out of shared or cloud-synced folders.";

    /// <summary>Returns the exit code, or null if the arguments do not form a command.</summary>
    public static int? Run(string[] args, TextWriter output, Func<string, long>? freeBytes)
    {
        if (args.Length == 0)
        {
            return null;
        }
        var (values, option, optionValue) = Split(args[1..]);
        return (args[0], values, option) switch
        {
            ("import", [_, ..], "--capsule") => Import(values, optionValue!, output, freeBytes),
            ("kit", [var kit], "--capsule") => AddKit(kit, optionValue!, output, freeBytes),
            ("check", [var capsule], null) => Check(capsule, output),
            ("export", [var capsule, var target], null) => Export(capsule, target, output, freeBytes),
            ("reread", [var capsule], null) => Reread(capsule, output),
            ("shape", [_, ..], "--out") => Shape(values, optionValue!, output),
            _ => null,
        };
    }

    /// <summary>Positional values and at most one "--name value"; anything else gives the option "?".</summary>
    private static (string[] Values, string? Option, string? OptionValue) Split(string[] args)
    {
        var values = new List<string>();
        string? option = null, optionValue = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith('-'))
            {
                values.Add(args[i]);
            }
            else if (option is null && i + 1 < args.Length)
            {
                option = args[i];
                optionValue = args[++i];
            }
            else
            {
                return ([], "?", null);
            }
        }
        return ([.. values], option, optionValue);
    }

    private static int Import(string[] inputs, string capsule, TextWriter output, Func<string, long>? freeBytes)
    {
        // looked at before the capsule is created, so a wrong input leaves nothing behind
        for (var i = 0; i < inputs.Length; i++)
        {
            if (!File.Exists(inputs[i]) && !Directory.Exists(inputs[i]))
            {
                throw new CapsuleException($"input {i + 1} does not exist");
            }
        }
        using var store = CapsuleStore.OpenOrCreate(capsule);
        var result = new Importer(store, freeBytes).Import(inputs);
        output.WriteLine($"capsule: {store.Root}");
        output.WriteLine(result.AlreadyPresent ? "these files are already in the capsule; nothing changed" : "imported");
        Print(result.Report, output);
        return 0;
    }

    private static int AddKit(string kit, string capsule, TextWriter output, Func<string, long>? freeBytes)
    {
        using var store = CapsuleStore.Open(capsule);
        output.WriteLine(Kit.Add(store, kit, freeBytes) ? "the kit is in the capsule" : "that kit is already in the capsule");
        return 0;
    }

    private static int Reread(string capsule, TextWriter output)
    {
        using var store = CapsuleStore.Open(capsule);
        Print(new Importer(store).Rebuild(), output);
        return 0;
    }

    private static int Check(string capsule, TextWriter output)
    {
        var root = Path.GetFullPath(capsule);
        if (!File.Exists(Path.Combine(root, "capsule.json")))
        {
            throw new CapsuleException($"no capsule at {root}");
        }
        // finish an interrupted change first; otherwise change nothing before looking
        if (Directory.Exists(Path.Combine(root, "data.old")) || Directory.Exists(Path.Combine(root, ".staging")))
        {
            using var recovered = CapsuleStore.Open(root);
        }
        var result = Checksums.Check(root);
        return Print(result, root, output);
    }

    private static int Export(string capsule, string target, TextWriter output, Func<string, long>? freeBytes)
    {
        using var store = CapsuleStore.Open(capsule);
        var result = Exporter.Export(store, target, freeBytes);
        if (!result.Ok)
        {
            output.WriteLine("the copy does not match the capsule and was removed");
            return Print(result, store.Root, output);
        }
        output.WriteLine($"copied and verified: {Path.GetFullPath(target)}");
        output.WriteLine(Unencrypted);
        return 0;
    }

    private static int Shape(string[] inputs, string file, TextWriter output)
    {
        var target = Path.GetFullPath(file);
        if (File.Exists(target) || Directory.Exists(target))
        {
            throw new CapsuleException($"already exists: {target}");
        }
        if (inputs.Any(i => target.StartsWith(Path.GetFullPath(i) + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
        {
            throw new CapsuleException("--out must not be inside a download");
        }
        try
        {
            using var set = DownloadSet.Open(inputs);
            using var writer = new StreamWriter(new FileStream(target, FileMode.CreateNew));
            writer.Write(ShapeReport.Create(set));
        }
        catch (InvalidDataException)
        {
            throw new CapsuleException("an input is damaged or not a ZIP file");
        }
        output.WriteLine($"written: {target}");
        output.WriteLine("It holds names of fields and counts only. Read it before you share it.");
        return 0;
    }

    private static int Print(CheckResult result, string root, TextWriter output)
    {
        if (result.Ok)
        {
            output.WriteLine($"ok: {Checksums.Read(root).Count} files match their checksums");
            return 0;
        }
        foreach (var (label, paths) in new[] { ("damaged", result.Damaged), ("missing", result.Missing), ("unexpected", result.Unexpected) })
        {
            output.WriteLine($"{label}: {paths.Count}");
            foreach (var path in paths.Take(20))
            {
                output.WriteLine($"  {Mask(path)}");
            }
        }
        output.WriteLine("Restore damaged or missing files from your second copy.");
        return 1;
    }

    [GeneratedRegex(@"^(capsule\.json|FORMAT\.md|checksums\.sha256|guide\.json|data/(index|report)\.json|data/chats/\d+\.json|media/[0-9a-f]{2}/[0-9a-f]{64}(\.[a-z0-9]+)?)$")]
    private static partial Regex OwnPath();

    [GeneratedRegex(@"^originals/\d+-[0-9a-f]{8}/")]
    private static partial Regex OriginalPrefix();

    /// <summary>Only paths this program names itself are shown; file names from downloads can name people.</summary>
    private static string Mask(string path)
    {
        if (OwnPath().IsMatch(path))
        {
            return path;
        }
        var original = OriginalPrefix().Match(path);
        return original.Success ? original.Value + "<file>" : "<other file>";
    }

    private static void Print(ImportReport r, TextWriter output)
    {
        static string Day(DateTimeOffset? d) => d?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "-";

        output.WriteLine($"chats: {r.Chats}");
        output.WriteLine($"messages: {r.Messages} ({Day(r.First)} to {Day(r.Last)})");
        if (r.MessagesPerYear.Count > 0)
        {
            output.WriteLine($"per year: {string.Join(", ", r.MessagesPerYear.OrderBy(y => y.Key).Select(y => $"{y.Key}: {y.Value}"))}");
        }
        output.WriteLine($"attachments: {r.Attachments} ({r.MissingAttachments} missing, {r.RemoteReferences} internet links)");
        for (var i = 0; i < r.Imports.Count; i++)
        {
            var import = r.Imports[i];
            output.WriteLine($"download {i + 1}: {import.Kind}, {import.Chats} chats, {import.Messages} messages ({Day(import.First)} to {Day(import.Last)})");
        }
        output.WriteLine($"not read: {r.UnreadableFiles} files, {r.SkippedRecords} records, {r.SkippedEntries} unsafe entries");
        if (r.UnknownFields.Count + r.UnknownTypes.Count > 0)
        {
            output.WriteLine($"unknown: {r.UnknownFields.Count} fields, {r.UnknownTypes.Count} message types (details in data/report.json)");
        }
        if (r.HtmlImports > 0)
        {
            output.WriteLine($"warning: {r.HtmlImports} download(s) are in HTML. They are kept; request them again with format JSON.");
        }
        if (r.UnreadImports > 0)
        {
            output.WriteLine($"warning: {r.UnreadImports} download(s) are kept but not yet readable.");
        }
        output.WriteLine(Unverified);
        output.WriteLine(Unencrypted);
    }
}
