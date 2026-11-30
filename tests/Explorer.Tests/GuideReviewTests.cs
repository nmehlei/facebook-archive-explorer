using FacebookArchive.Capsule;
using FacebookArchive.Web;

namespace FacebookArchive.Tests;

public sealed class GuideReviewTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private string Root => _dir["Facebook Capsule"];

    private CapsuleStore Create() => CapsuleStore.OpenOrCreate(Root);

    private string Zip(string name = "a.zip", long ts = 1) => TestZip.Create(_dir[name],
        ("messages/inbox/a_1/message_1.json", $$"""{"messages":[{"sender_name":"A","timestamp_ms":{{ts}}}]}"""));

    private static ImportReport Import(CapsuleStore store, params string[] inputs) => new Importer(store, Disk.Plenty).Import(inputs).Report;

    private static bool Done(CapsuleStore store, string step) => GuideStore
        .Evaluate(store.Manifest, Importer.ReadReport(store.Root), GuideStore.Read(store.Root)).Single(s => s.Id == step).Done;

    [Fact]
    public void Opening_NeverReplacesAMissingChecksumList()
    {
        using (var store = Create())
        {
            Import(store, Zip());
        }
        File.AppendAllText(Path.Combine(Root, "data/chats/000001.json"), " ");
        File.Delete(Path.Combine(Root, Checksums.FileName));

        using (var store = CapsuleStore.Open(Root))
        {
            GuideStore.SetDone(store, "save-files", true);
        }

        Assert.Equal([Checksums.FileName], Checksums.Check(Root).Missing);
    }

    [Fact]
    public void ALockThatCannotBeWritten_IsAnOrdinaryError()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Create().Dispose();
        File.SetUnixFileMode(Path.Combine(Root, ".lock"), UnixFileMode.UserRead);

        Assert.Throws<CapsuleException>(() => CapsuleStore.Open(Root));
        var state = new AppState(new AppPaths(_dir["s"], _dir["d"], Root), Root, null);
        state.Recover();
        File.SetUnixFileMode(Path.Combine(Root, ".lock"), UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    [Theory]
    [InlineData("facebook capsule/copy")]
    [InlineData("link/copy")]
    public void ACopyInsideTheCapsule_IsRefused_HoweverThePathIsWritten(string target)
    {
        using var store = Create();
        Import(store, Zip());
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(_dir["link"], Root);
        }

        Assert.Throws<CapsuleException>(() => Exporter.Export(store, _dir[target], Disk.Plenty));
        Assert.True(Checksums.Check(Root).Ok);
    }

    [Theory]
    [InlineData("notes.txt")]
    [InlineData("project/messages/en.json")]
    [InlineData("old/export/your_facebook_activity/x.json")]
    public void AFolderThatIsNotADownload_IsRefused(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_dir["Documents/" + file])!);
        File.WriteAllText(_dir["Documents/" + file], "{}");
        File.WriteAllText(_dir["Documents/other.txt"], "x");
        using var store = Create();

        Assert.Throws<CapsuleException>(() => Import(store, _dir["Documents"]));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(Root, "originals")));
    }

    [Theory]
    [InlineData("your_facebook_activity/messages/inbox/a_1/message_1.json", "{}")]
    [InlineData("wrapper/your_facebook_activity/messages/inbox/a_1/photos/p.jpg", "x")]
    [InlineData("Anna_1.json", """{"participants":["A"],"threadName":"x","messages":[]}""")]
    public void AnUnpackedDownload_IsAccepted(string file, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_dir["unpacked/" + file])!);
        File.WriteAllText(_dir["unpacked/" + file], content);
        using var store = Create();

        Import(store, _dir["unpacked"]);

        Assert.Single(store.Manifest.Imports);
    }

    [Fact]
    public void AddFiles_CannotBeTicked_AndTheReportCheckAppliesToWhatWasThereThen()
    {
        using var store = Create();

        Assert.Throws<CapsuleException>(() => GuideStore.SetDone(store, "add-files", true));
        Assert.Throws<CapsuleException>(() => GuideStore.SetDone(store, "check-report", true));
        Import(store, Zip());
        GuideStore.SetDone(store, "check-report", true);
        Assert.True(Done(store, "check-report"));
        Import(store, Zip("b.zip", 2));
        Assert.False(Done(store, "check-report"));
    }

    [Fact]
    public void ALeftoverTemporaryGuideFile_DoesNotFailTheCheck()
    {
        Create().Dispose();
        File.WriteAllText(Path.Combine(Root, "guide.json.tmp"), "half");

        Assert.True(Checksums.Check(Root).Ok);
    }

    [Fact]
    public void TheRedirectPage_KeepsTheLinkOffTheCommandLine()
    {
        using var redirect = BrowserLauncher.WriteRedirect("http://127.0.0.1:1/?token=abc");

        Assert.DoesNotContain("abc", redirect.Path);
        Assert.Contains("url=http://127.0.0.1:1/?token=abc", File.ReadAllText(redirect.Path));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(Path.GetDirectoryName(redirect.Path)!));
        }
    }
}
