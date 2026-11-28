using FacebookArchive.Capsule;

namespace FacebookArchive.Tests;

public sealed class ExporterTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly CapsuleStore _store;

    public ExporterTests()
    {
        _store = CapsuleStore.OpenOrCreate(_dir["capsule"]);
        new Importer(_store, Disk.Plenty).Import([TestZip.Create(_dir["a.zip"],
            ("messages/inbox/a_1/message_1.json", """{"messages":[{"sender_name":"A","timestamp_ms":1}]}"""))]);
    }

    public void Dispose()
    {
        _store.Dispose();
        _dir.Dispose();
    }

    [Fact]
    public void Export_CopyPassesCheck_AndCanBeOpened()
    {
        Assert.True(Exporter.Export(_store, _dir["copy"], Disk.Plenty).Ok);

        Assert.True(Checksums.Check(_dir["copy"]).Ok);
        using var copy = CapsuleStore.Open(_dir["copy"]);
        Assert.Equal(_store.Manifest.CapsuleId, copy.Manifest.CapsuleId);
        Assert.False(Directory.Exists(_dir["copy.partial"]));
    }

    [Fact]
    public void DamagedSource_IsRefused()
    {
        File.AppendAllText(Path.Combine(_store.Root, "data/index.json"), " ");

        Assert.Throws<CapsuleException>(() => Exporter.Export(_store, _dir["copy"], Disk.Plenty));
        Assert.False(Directory.Exists(_dir["copy"]));
    }

    [Fact]
    public void NonEmptyTarget_IsRefused_AndUntouched()
    {
        Directory.CreateDirectory(_dir["copy"]);
        File.WriteAllText(_dir["copy/mine.txt"], "x");

        Assert.Throws<CapsuleException>(() => Exporter.Export(_store, _dir["copy"], Disk.Plenty));
        Assert.Single(Directory.GetFileSystemEntries(_dir["copy"]));
    }

    [Fact]
    public void TargetInsideCapsule_IsRefused() =>
        Assert.Throws<CapsuleException>(() => Exporter.Export(_store, Path.Combine(_store.Root, "copy"), Disk.Plenty));

    [Fact]
    public void NotEnoughSpace_IsRefused()
    {
        Assert.Throws<CapsuleException>(() => Exporter.Export(_store, _dir["copy"], _ => 0));
        Assert.False(Directory.Exists(_dir["copy"]));
    }
}
