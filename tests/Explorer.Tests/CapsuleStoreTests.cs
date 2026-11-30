using FacebookArchive.Capsule;

namespace FacebookArchive.Tests;

public sealed class CapsuleStoreTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private string Root => _dir["capsule"];

    private string In(string relative) => Path.Combine(Root, relative);

    private void Create()
    {
        using var store = CapsuleStore.OpenOrCreate(Root);
    }

    private void Reopen()
    {
        using var store = CapsuleStore.Open(Root);
    }

    private void WriteIndex(string dataDir, int generation)
    {
        Directory.CreateDirectory(In(dataDir));
        File.WriteAllText(In($"{dataDir}/index.json"), $$"""{"formatVersion":1,"generation":{{generation}},"chats":[]}""");
    }

    [Fact]
    public void Create_WritesLayout_AndCheckPasses()
    {
        Create();

        Assert.True(File.Exists(In("capsule.json")));
        Assert.True(File.Exists(In("FORMAT.md")));
        Assert.True(File.Exists(In("data/index.json")));
        Assert.True(Checksums.Check(Root).Ok);
    }

    [Fact]
    public void NonEmptyUnrelatedFolder_IsRefused_AndUntouched()
    {
        Directory.CreateDirectory(Root);
        File.WriteAllText(In("holiday.txt"), "x");

        Assert.Throws<CapsuleException>(() => CapsuleStore.OpenOrCreate(Root));
        Assert.Equal(["holiday.txt"], Directory.GetFileSystemEntries(Root).Select(Path.GetFileName));
    }

    [Fact]
    public void Open_RequiresACapsule() => Assert.Throws<CapsuleException>(() => CapsuleStore.Open(Root));

    [Fact]
    public void SecondOpen_IsRefused()
    {
        using var first = CapsuleStore.OpenOrCreate(Root);

        Assert.Throws<CapsuleException>(() => CapsuleStore.Open(Root));
    }

    [Fact]
    public void NewerFormat_IsRefusedForWriting()
    {
        Create();
        File.WriteAllText(In("capsule.json"), File.ReadAllText(In("capsule.json")).Replace("\"formatVersion\": 1", "\"formatVersion\": 2"));

        Assert.Throws<CapsuleException>(() => CapsuleStore.OpenOrCreate(Root));
    }

    [Fact]
    public void Recovery_CrashBeforeManifest_RestoresOldData_AndRemovesNewOriginal()
    {
        Create();
        Directory.Move(In("data"), In("data.old"));
        WriteIndex("data", 1); // swapped in, but capsule.json still says generation 0
        Directory.CreateDirectory(In("originals/0001-abcdef12"));
        File.WriteAllText(In("originals/0001-abcdef12/x"), "x");
        File.WriteAllText(In("originals/0001-abcdef12/.pending"), ""); // written by an import until it commits
        Directory.CreateDirectory(In(".staging"));

        Reopen();

        Assert.Contains("\"generation\": 0", File.ReadAllText(In("data/index.json")));
        Assert.False(Directory.Exists(In("data.old")));
        Assert.False(Directory.Exists(In("originals/0001-abcdef12")));
        Assert.False(Directory.Exists(In(".staging")));
        Assert.True(Checksums.Check(Root).Ok);
    }

    [Fact]
    public void Recovery_NeverDeletesOriginalsThatAnImportFinished()
    {
        // e.g. capsule.json restored from an older copy
        Create();
        Directory.CreateDirectory(In("originals/0001-abcdef12"));
        File.WriteAllText(In("originals/0001-abcdef12/x"), "x");

        Reopen();

        Assert.True(File.Exists(In("originals/0001-abcdef12/x")));
        Assert.Equal(["originals/0001-abcdef12/x"], Checksums.Check(Root).Unexpected);
    }

    [Fact]
    public void Recovery_CrashAfterManifest_KeepsNewData()
    {
        Create();
        Directory.Move(In("data"), In("data.old"));
        WriteIndex("data", 1);
        File.WriteAllText(In("capsule.json"), File.ReadAllText(In("capsule.json")).Replace("\"generation\": 0", "\"generation\": 1"));

        Reopen();

        Assert.Contains("\"generation\":1", File.ReadAllText(In("data/index.json")));
        Assert.False(Directory.Exists(In("data.old")));
        Assert.True(Checksums.Check(Root).Ok); // stale checksum file was rewritten
    }

    [Fact]
    public void Recovery_DoesNotBlessADamagedOrMissingOriginal()
    {
        using (var store = CapsuleStore.OpenOrCreate(Root))
        {
            Directory.CreateDirectory(In("originals/0001-a/zip/0"));
            File.WriteAllText(In("originals/0001-a/zip/0/a.zip"), "good");
            File.WriteAllText(In("originals/0001-a/zip/0/b.zip"), "gone");
            var files = new[] { "a.zip", "b.zip" }
                .Select(n => $"originals/0001-a/zip/0/{n}")
                .Select(p => new OriginalFile(p, 4, Checksums.HashFile(In(p))))
                .ToList();
            WriteIndex(".staging/data", 1);
            store.Commit(store.Manifest with { Generation = 1, Imports = [new("0001-a", DateTimeOffset.UnixEpoch, files)] }, In(".staging/data"));
        }
        File.WriteAllText(In("originals/0001-a/zip/0/a.zip"), "evil");
        File.Delete(In("originals/0001-a/zip/0/b.zip"));
        // an out-of-date list is rewritten on the next open
        File.WriteAllText(In("checksums.sha256"), File.ReadAllText(In("checksums.sha256")).Replace("# generation 1", "# generation 0"));

        Reopen();
        var result = Checksums.Check(Root);

        Assert.Equal(["originals/0001-a/zip/0/a.zip"], result.Damaged);
        Assert.Equal(["originals/0001-a/zip/0/b.zip"], result.Missing);
    }

    [Fact]
    public void Check_ReportsDamaged_Missing_Unexpected()
    {
        Create();
        File.AppendAllText(In("FORMAT.md"), "x");
        File.Delete(In("data/index.json"));
        File.WriteAllText(In("stray"), "x");
        File.WriteAllText(In(".DS_Store"), "x");

        var result = Checksums.Check(Root);

        Assert.False(result.Ok);
        Assert.Equal(["FORMAT.md"], result.Damaged);
        Assert.Equal(["data/index.json"], result.Missing);
        Assert.Equal(["stray"], result.Unexpected);
    }
}
