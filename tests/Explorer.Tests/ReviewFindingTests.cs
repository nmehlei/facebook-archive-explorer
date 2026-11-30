using FacebookArchive.Capsule;
using FacebookArchive.Import;

namespace FacebookArchive.Tests;

public sealed class ReviewFindingTests : IDisposable
{
    private const string Thread = "your_facebook_activity/messages/inbox/anna_1001";
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private string Root => _dir["capsule"];

    private string In(string relative) => Path.Combine(Root, relative);

    private static string Messages(params long[] timestamps) =>
        $$"""{"participants":[{"name":"Anna"}],"title":"Anna","messages":[{{string.Join(',', timestamps.Select(t => $$"""{"sender_name":"Anna","timestamp_ms":{{t}}}"""))}}]}""";

    private string Zip(string name, params (string, string)[] entries) => TestZip.Create(_dir[name], entries);

    private string Basic(string name, long ts, string photo) => Zip(name,
        ($"{Thread}/message_1.json",
         $$"""{"title":"Anna","messages":[{"sender_name":"Anna","timestamp_ms":{{ts}},"photos":[{"uri":"{{Thread}}/photos/{{photo}}"}]}]}"""),
        ($"{Thread}/photos/{photo}", photo));

    private ImportReport Import(params string[] inputs)
    {
        using var store = CapsuleStore.OpenOrCreate(Root);
        return new Importer(store, Disk.Plenty).Import(inputs).Report;
    }

    private void Reopen()
    {
        using var store = CapsuleStore.Open(Root);
    }

    [Fact]
    public void TwoDownloadsInOneRun_BothAreRead()
    {
        var older = Zip("old.zip", ($"{Thread}/message_1.json", Messages(1, 2)));
        var newer = Zip("new.zip", ($"{Thread}/message_1.json", Messages(2, 3)));

        Assert.Equal(3, Import(older, newer).Messages);
    }

    [Fact]
    public void OperatingSystemFilesInAFolderImport_DoNotBreakCheck()
    {
        Directory.CreateDirectory(_dir[$"unpacked/{Thread}"]);
        File.WriteAllText(_dir[$"unpacked/{Thread}/message_1.json"], Messages(1));
        File.WriteAllText(_dir["unpacked/.DS_Store"], "finder");
        File.WriteAllText(_dir["unpacked/Thumbs.db"], "windows");

        Import(_dir["unpacked"]);
        File.WriteAllText(In("originals/.DS_Store"), "added later by Finder");
        File.WriteAllText(In("data/._index.json"), "added by macOS on a foreign disk");

        Assert.True(Checksums.Check(Root).Ok);
    }

    [Fact]
    public void FailureAfterTheCommit_KeepsTheNewMedia()
    {
        Import(Basic("a.zip", 1, "first.jpg"));
        Directory.CreateDirectory(In("checksums.sha256.tmp")); // makes writing the checksums fail

        Assert.ThrowsAny<Exception>(() => Import(Basic("b.zip", 2, "second.jpg")));
        Directory.Delete(In("checksums.sha256.tmp"));
        Reopen();

        Assert.Equal(2, Directory.GetFiles(In("media"), "*", SearchOption.AllDirectories).Length);
        Assert.True(Checksums.Check(Root).Ok);
    }

    [Fact]
    public void Check_NoticesMediaTheDataRefersTo_EvenIfNotListed()
    {
        Import(Basic("a.zip", 1, "first.jpg"));
        var media = Directory.GetFiles(In("media"), "*", SearchOption.AllDirectories).Single();
        var relative = Path.GetRelativePath(Root, media).Replace(Path.DirectorySeparatorChar, '/');
        File.Delete(media);
        File.WriteAllLines(In(Checksums.FileName), File.ReadAllLines(In(Checksums.FileName)).Where(l => !l.EndsWith(relative, StringComparison.Ordinal)));

        Assert.Equal([relative], Checksums.Check(Root).Missing);
    }

    [Fact]
    public void MediaLeftByACrashedImport_IsRemovedOnOpen()
    {
        Import(Basic("a.zip", 1, "first.jpg"));
        var orphan = In($"media/aa/{new string('a', 64)}.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(orphan)!);
        File.WriteAllText(orphan, "half an import");
        Directory.CreateDirectory(In(".staging"));

        Reopen();

        Assert.False(File.Exists(orphan));
        Assert.Single(Directory.GetFiles(In("media"), "*", SearchOption.AllDirectories));
        Assert.True(Checksums.Check(Root).Ok);
    }

    [Fact]
    public void EncryptedChats_AreRecognisedByAnyMessage_AndFailuresAreCounted()
    {
        var report = Import(Zip("e.zip",
            ("late.json", """{"participants":["A"],"threadName":"x","messages":[{"timestamp":1},{"senderName":"A","timestamp":1700000000000}]}"""),
            ("strange.json", """{"participants":["A"],"threadName":"y","messages":[{"author":"A","when":1}]}"""),
            ("broken.json", "{\"messages\":[")));

        Assert.Equal((1, 2, 2), (report.Chats, report.Messages, report.UnreadableFiles));
    }

    [Fact]
    public void LinksSkippedInAFolderImport_AreCounted()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Directory.CreateDirectory(_dir[$"unpacked/{Thread}"]);
        File.WriteAllText(_dir[$"unpacked/{Thread}/message_1.json"], Messages(1));
        File.CreateSymbolicLink(_dir["unpacked/link"], _dir[$"unpacked/{Thread}/message_1.json"]);

        Assert.Equal(1, Import(_dir["unpacked"]).SkippedEntries);
    }

    [Fact]
    public void AnOriginalTheManifestDoesNotKnow_StaysUnexpected_AfterTheNextImport()
    {
        Import(Basic("a.zip", 1, "first.jpg"));
        Directory.CreateDirectory(In("originals/0009-deadbeef"));
        File.WriteAllText(In("originals/0009-deadbeef/x"), "from a newer capsule.json");

        Import(Basic("b.zip", 2, "second.jpg"));

        Assert.Equal(["originals/0009-deadbeef/x"], Checksums.Check(Root).Unexpected);
    }

    [Fact]
    public void CapsuleFolderCreatedBeforehand_BecomesPrivate()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Directory.CreateDirectory(Root);
        File.SetUnixFileMode(Root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

        CapsuleStore.OpenOrCreate(Root).Dispose();

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(Root));
    }
}
