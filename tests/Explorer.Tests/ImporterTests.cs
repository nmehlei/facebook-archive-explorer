using System.IO.Compression;
using FacebookArchive.Capsule;

namespace FacebookArchive.Tests;

public sealed class ImporterTests : IDisposable
{
    private const string Thread = "your_facebook_activity/messages/inbox/anna_1001";
    private readonly TempDir _dir = new();
    private readonly CapsuleStore _store;

    public ImporterTests() => _store = CapsuleStore.OpenOrCreate(_dir["capsule"]);

    public void Dispose()
    {
        _store.Dispose();
        _dir.Dispose();
    }

    private string In(string relative) => Path.Combine(_store.Root, relative);

    private ImportResult Import(params string[] paths) => new Importer(_store, Disk.Plenty).Import(paths);

    private static string Messages(params string[] messages) =>
        $$"""{"participants":[{"name":"Anna"}],"title":"Anna","messages":[{{string.Join(',', messages)}}]}""";

    private static string Msg(long ts, string extra = "") =>
        $$"""{"sender_name":"Anna","timestamp_ms":{{ts}}{{extra}}}""";

    private static string Photo(string name) => $$""","photos":[{"uri":"{{Thread}}/photos/{{name}}"}]""";

    private string Zip(string name, params (string, string)[] entries) => TestZip.Create(_dir[name], entries);

    private string Basic(string name = "a.zip") => Zip(name,
        ($"{Thread}/message_1.json", Messages(Msg(1_700_000_000_000, ""","content":"ð\u009f\u0091\u008d" """ + Photo("p.jpg")))),
        ($"{Thread}/photos/p.jpg", "picture"));

    private Dictionary<string, string> Snapshot() => Directory
        .GetFiles(_store.Root, "*", SearchOption.AllDirectories)
        .Where(f => !f.EndsWith(".lock", StringComparison.Ordinal))
        .ToDictionary(f => Path.GetRelativePath(_store.Root, f), Checksums.HashFile);

    [Fact]
    public void TheSameDownloadTwiceInOneImport_IsKeptAndCountedOnce()
    {
        var zip = Basic();
        var copy = _dir["a (1).zip"];
        File.Copy(zip, copy);

        var report = Import(zip, copy).Report;

        Assert.Single(Directory.GetFiles(In("originals"), "*", SearchOption.AllDirectories));
        Assert.Equal(report.Messages, Assert.Single(report.Imports).Messages);
    }

    [Fact]
    public void Import_KeepsOriginalByteForByte()
    {
        var zip = Basic();

        Import(zip);

        var kept = Assert.Single(Directory.GetFiles(In("originals"), "*", SearchOption.AllDirectories));
        Assert.Equal(File.ReadAllBytes(zip), File.ReadAllBytes(kept));
        Assert.EndsWith(Path.Combine("zip", "0", "a.zip"), kept, StringComparison.Ordinal);
    }

    [Fact]
    public void Import_WritesData_Media_Report_AndCheckPasses()
    {
        var result = Import(Basic());

        Assert.False(result.AlreadyPresent);
        Assert.Equal((1, 1, 1, 0), (result.Report.Chats, result.Report.Messages, result.Report.Attachments, result.Report.MissingAttachments));
        Assert.Equal(1, result.Report.MessagesPerYear[2023]);
        Assert.Equal("regular", Assert.Single(result.Report.Imports).Kind);
        var chat = File.ReadAllText(In("data/chats/000001.json"));
        using var parsed = System.Text.Json.JsonDocument.Parse(chat);
        Assert.Equal("👍", parsed.RootElement.GetProperty("messages")[0].GetProperty("text").GetString());
        Assert.Contains("\"mediaPath\": \"media/", chat);
        Assert.Equal("picture", File.ReadAllText(Assert.Single(Directory.GetFiles(In("media"), "*.jpg", SearchOption.AllDirectories))));
        Assert.True(File.Exists(In("data/report.json")));
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void ImportAgain_IsAlreadyPresent_AndChangesNothing()
    {
        var zip = Basic();
        Import(zip);
        var before = Snapshot();

        Assert.True(Import(zip).AlreadyPresent);
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void AttachmentInSecondRunsZip_Resolves()
    {
        var first = Zip("part1.zip", ($"{Thread}/message_1.json", Messages(Msg(1, Photo("later.jpg")))));
        var second = Zip("part2.zip", ($"{Thread}/photos/later.jpg", "late"));

        Assert.Equal(1, Import(first).Report.MissingAttachments);
        Assert.Equal(0, Import(second).Report.MissingAttachments);
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void MissingAttachment_IsCounted_RemoteUriNotMissing()
    {
        var report = Import(Zip("a.zip", ($"{Thread}/message_1.json",
            Messages(Msg(1, Photo("gone.jpg") + ""","sticker":{"uri":"https://example.invalid/s.png"}"""))))).Report;

        Assert.Equal((2, 1, 1), (report.Attachments, report.MissingAttachments, report.RemoteReferences));
    }

    [Fact]
    public void FolderInput_IsImported()
    {
        ZipFile.ExtractToDirectory(Basic(), _dir["unpacked"]);

        Assert.Equal(0, Import(_dir["unpacked"]).Report.MissingAttachments);
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void FolderHoldingZips_IsRefused()
    {
        Directory.CreateDirectory(_dir["downloads"]);
        TestZip.Create(_dir["downloads/a.zip"], ("x", "1"));

        Assert.Throws<CapsuleException>(() => Import(_dir["downloads"]));
        Assert.Empty(Directory.GetFileSystemEntries(In("originals")));
    }

    [Fact]
    public void CorruptZip_LeavesCapsuleUnchanged()
    {
        Import(Basic());
        var before = Snapshot();
        var bytes = File.ReadAllBytes(Basic("b.zip"));
        File.WriteAllBytes(_dir["b.zip"], bytes[..(bytes.Length / 2)]);

        Assert.Throws<CapsuleException>(() => Import(_dir["b.zip"]));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void DamagedEntryInsideAZip_IsRefused()
    {
        using (var zip = ZipFile.Open(_dir["c.zip"], ZipArchiveMode.Create))
        {
            using var stream = zip.CreateEntry("x.bin", CompressionLevel.NoCompression).Open();
            stream.Write("AAAAAAAAAAAAAAAA"u8);
        }
        var bytes = File.ReadAllBytes(_dir["c.zip"]);
        bytes[bytes.AsSpan().IndexOf("AAAAAAAA"u8)] = (byte)'B';
        File.WriteAllBytes(_dir["c.zip"], bytes);

        Assert.Throws<CapsuleException>(() => Import(_dir["c.zip"]));
        Assert.Empty(Directory.GetFileSystemEntries(In("originals")));
    }

    [Fact]
    public void FailureMidRebuild_LeavesCapsuleUnchanged()
    {
        Import(Basic());
        File.AppendAllText(Directory.GetFiles(In("originals"), "a.zip", SearchOption.AllDirectories)[0], "damage");
        var before = Snapshot();

        Assert.Throws<CapsuleException>(() => Import(Zip("b.zip", ($"{Thread}/message_1.json", Messages(Msg(2))))));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void NotEnoughSpace_IsRefusedBeforeCopying()
    {
        var before = Snapshot();

        Assert.Throws<CapsuleException>(() => new Importer(_store, _ => 0).Import([Basic()]));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void FreeSpace_CountsWhatTheZipExpandsTo_NotOnlyItsOwnSize()
    {
        var zip = Zip("big.zip", ($"{Thread}/message_1.json", Messages(Msg(1))), ($"{Thread}/photos/zeros.jpg", new string('a', 60 * 1024 * 1024)));
        var before = Snapshot();

        // the ZIP itself is tiny (it compresses to almost nothing), but it holds 60 MB
        Assert.True(new FileInfo(zip).Length < 1024 * 1024);
        Assert.Throws<CapsuleException>(() => new Importer(_store, _ => 530L * 1024 * 1024).Import([zip]));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void AMessageFileWithAnAbsurdNumber_DoesNotStopTheImport()
    {
        var report = Import(Zip("a.zip",
            ($"{Thread}/message_1.json", Messages(Msg(1_700_000_000_000))),
            ($"{Thread}/message_99999999999999999999.json", Messages(Msg(1))))).Report;

        Assert.Equal(1, report.Messages);
    }

    [Fact]
    public void InputInsideCapsule_AndCapsuleInsideInput_AreRefused()
    {
        var inside = TestZip.Create(In("inside.zip"), ("x", "1"));

        Assert.Throws<CapsuleException>(() => Import(inside));
        Assert.Throws<CapsuleException>(() => Import(_dir.Path));
    }

    [Fact]
    public void UnknownContent_IsKeptAndCountedUnread()
    {
        var report = Import(Zip("a.zip", ("something/else.json", """{"a":1}"""))).Report;

        Assert.Equal((1, 0), (report.UnreadImports, report.Chats));
        Assert.Single(Directory.GetFiles(In("originals"), "a.zip", SearchOption.AllDirectories));
    }

    [Fact]
    public void HtmlDownload_IsKeptAndCounted() =>
        Assert.Equal(1, Import(Zip("a.zip", ($"{Thread}/message_1.html", "<html>"))).Report.HtmlImports);

    [Fact]
    public void Rebuild_ReproducesSameChatFiles_AndRepairsDamagedMedia()
    {
        Import(Basic());
        var chat = File.ReadAllText(In("data/chats/000001.json"));
        var media = Directory.GetFiles(In("media"), "*", SearchOption.AllDirectories)[0];
        File.WriteAllText(media, "damaged");

        new Importer(_store).Rebuild();

        Assert.Equal(chat, File.ReadAllText(In("data/chats/000001.json")));
        Assert.Equal("picture", File.ReadAllText(media));
        Assert.True(Checksums.Check(_store.Root).Ok);
    }
}
