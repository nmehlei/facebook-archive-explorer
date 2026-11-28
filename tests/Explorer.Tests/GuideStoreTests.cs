using FacebookArchive.Capsule;

namespace FacebookArchive.Tests;

public sealed class GuideStoreTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly CapsuleStore _store;

    public GuideStoreTests() => _store = CapsuleStore.OpenOrCreate(_dir["capsule"]);

    public void Dispose()
    {
        _store.Dispose();
        _dir.Dispose();
    }

    private ImportReport Import(string name = "a.zip", long ts = 1) => new Importer(_store, Disk.Plenty).Import(
        [TestZip.Create(_dir[name], ("messages/inbox/a_1/message_1.json", $$"""{"messages":[{"sender_name":"A","timestamp_ms":{{ts}}}]}"""))]).Report;

    private Dictionary<string, bool> Steps(ImportReport report) =>
        GuideStore.Evaluate(_store.Manifest, report, GuideStore.Read(_store.Root)).ToDictionary(s => s.Id, s => s.Done);

    [Fact]
    public void SetDone_Persists_AndCheckStillPasses()
    {
        GuideStore.SetDone(_store, "request-regular", true);
        GuideStore.SetDone(_store, "check-report", true);
        GuideStore.SetDone(_store, "check-report", false);

        Assert.Equal(["request-regular"], GuideStore.Read(_store.Root).Done);
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void SetDone_DoesNotBlessDamagedFiles()
    {
        Import();
        File.AppendAllText(Path.Combine(_store.Root, "data/index.json"), " ");

        GuideStore.SetDone(_store, "check-report", true);

        Assert.Equal(["data/index.json"], Checksums.Check(_store.Root).Damaged);
    }

    [Fact]
    public void ImportKeepsGuide_AndCheckPasses()
    {
        GuideStore.SetDone(_store, "request-e2ee", true);

        Import();

        Assert.Equal(["request-e2ee"], GuideStore.Read(_store.Root).Done);
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void Evaluate_TicksFromImports()
    {
        var steps = Steps(Import());

        Assert.True(steps["request-regular"] && steps["save-files"] && steps["add-files"]);
        Assert.False(steps["request-e2ee"] || steps["check-report"] || steps["second-copy"]);
        Assert.Equal(GuideStore.Steps, steps.Keys);
    }

    [Fact]
    public void SecondCopy_IsStaleAfterANewImport()
    {
        var report = Import();
        GuideStore.RecordCopy(_store, "/somewhere", DateTimeOffset.UtcNow);
        Assert.True(Steps(report)["second-copy"]);

        Thread.Sleep(20);
        report = Import("b.zip", 2);

        Assert.False(Steps(report)["second-copy"]);
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Theory]
    [InlineData("bogus")]
    [InlineData("second-copy")]
    public void UnknownStep_IsRefused(string step) => Assert.Throws<CapsuleException>(() => GuideStore.SetDone(_store, step, true));
}
