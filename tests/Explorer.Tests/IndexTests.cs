using FacebookArchive.Capsule;
using FacebookArchive.Demo;
using FacebookArchive.Index;
using Microsoft.Data.Sqlite;

namespace FacebookArchive.Tests;

public sealed class IndexTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private static long Scalar(string db, string sql)
    {
        using var c = new SqliteConnection($"Data Source={db};Mode=ReadOnly;Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    [Fact]
    public async Task Builds_FromFakeDownloads_WithCounts()
    {
        var downloads = MetaDownloadWriter.Write(_dir["downloads"]);
        Assert.Equal(0, await Program.RunAsync(["import", .. downloads, "--capsule", _dir["capsule"]], new StringWriter(), new StringWriter(), Disk.Plenty));
        var report = ImporterReport(_dir["capsule"]);

        var path = IndexBuilder.EnsureCurrent(CapsuleReader.Snapshot(_dir["capsule"]), _dir["cache"]);

        Assert.Equal(report.Chats, Scalar(path, "SELECT COUNT(*) FROM chats"));
        Assert.Equal(report.Messages, Scalar(path, "SELECT COUNT(*) FROM messages"));
        Assert.Equal(report.Messages, Scalar(path, "SELECT COUNT(*) FROM messages_fts"));
    }

    private static ImportReport ImporterReport(string root) => Importer.ReadReport(root);

    [Fact]
    public void RebuildsOnlyWhenGenerationChanges()
    {
        FakeCapsule.Write(_dir["c"], 1, null, ("A", [new(1000, "x", "one")]));
        var snap = CapsuleReader.Snapshot(_dir["c"]);
        var path = IndexBuilder.EnsureCurrent(snap, _dir["cache"]);
        var stamp = File.GetLastWriteTimeUtc(path);
        Thread.Sleep(20);

        IndexBuilder.EnsureCurrent(snap, _dir["cache"]);
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));

        FakeCapsule.Write(_dir["c"], 2, null, ("A", [new(1000, "x", "one"), new(2000, "x", "two")]));
        IndexBuilder.EnsureCurrent(CapsuleReader.Snapshot(_dir["c"]), _dir["cache"]);
        Assert.Equal(2, Scalar(path, "SELECT COUNT(*) FROM messages"));
    }

    [Fact]
    public void HandlesEmptyUntextedAndOddTimestamps()
    {
        FakeCapsule.Write(_dir["c"], 1, null,
            ("Empty", []),
            ("Odd", [new(32503680000000, "a", "future"), new(0, "a", null), new(5000, "b", "middle"), new(-5, "b", "negative")]));

        var path = IndexBuilder.EnsureCurrent(CapsuleReader.Snapshot(_dir["c"]), _dir["cache"]);

        Assert.Equal(2, Scalar(path, "SELECT COUNT(*) FROM chats"));
        Assert.Equal(4, Scalar(path, "SELECT COUNT(*) FROM messages"));
        Assert.Equal(0, Scalar(path, "SELECT message_count FROM chats WHERE title='Empty'"));
        Assert.Equal(-5, Scalar(path, "SELECT first_ms FROM chats WHERE title='Odd'"));
    }

    [Fact]
    public void Builds_AChatWith200000Messages()
    {
        var many = Enumerable.Range(0, 200_000).Select(i => new FakeCapsule.Msg(1_000_000 + i, i % 2 == 0 ? "a" : "b", $"word{i}")).ToArray();
        FakeCapsule.Write(_dir["c"], 1, null, ("Big", many));

        var path = IndexBuilder.EnsureCurrent(CapsuleReader.Snapshot(_dir["c"]), _dir["cache"]);

        Assert.Equal(200_000, Scalar(path, "SELECT message_count FROM chats"));
    }

    [Fact]
    public void CachePathUsesIdNotPath()
    {
        FakeCapsule.Write(_dir["secret-folder-name"], 1, null, ("A", []));
        var path = IndexBuilder.EnsureCurrent(CapsuleReader.Snapshot(_dir["secret-folder-name"]), _dir["cache"]);

        Assert.DoesNotContain("secret-folder-name", path);
        Assert.Contains("11111111-2222-3333-4444-555555555555", path);
    }

    [Fact]
    public void NeverTouchesCapsule()
    {
        FakeCapsule.Write(_dir["c"], 1, "me", ("A", [new(1, "me", "hi")]));
        var before = Directory.GetFiles(_dir["c"], "*", SearchOption.AllDirectories).Order().ToList();

        IndexBuilder.EnsureCurrent(CapsuleReader.Snapshot(_dir["c"]), _dir["cache"]);

        Assert.Equal(before, Directory.GetFiles(_dir["c"], "*", SearchOption.AllDirectories).Order().ToList());
    }

    [Fact]
    public void Snapshot_RefusesMissingNewerAndMidChangeCapsules()
    {
        Assert.Throws<CapsuleException>(() => CapsuleReader.Snapshot(_dir["nothing"]));
        FakeCapsule.Write(_dir["c"], 2, null, ("A", []));
        File.WriteAllText(_dir["c/capsule.json"], """{"formatVersion":99,"capsuleId":"x","generation":2}""");
        Assert.Throws<CapsuleException>(() => CapsuleReader.Snapshot(_dir["c"]));
        File.WriteAllText(_dir["c/capsule.json"], """{"formatVersion":1,"capsuleId":"11111111-2222-3333-4444-555555555555","generation":3}""");
        Assert.Throws<CapsuleChangingException>(() => CapsuleReader.Snapshot(_dir["c"]));
    }

    [Theory]
    [InlineData("../../evil")]
    [InlineData("/etc/x")]
    [InlineData("not-a-guid")]
    public void Snapshot_RefusesACapsuleIdThatIsNotAGuid(string id)
    {
        FakeCapsule.Write(_dir["c"], 1, null, ("A", []));
        File.WriteAllText(_dir["c/capsule.json"], $$"""{"formatVersion":1,"capsuleId":"{{id}}","generation":1}""");

        Assert.Throws<CapsuleException>(() => CapsuleReader.Snapshot(_dir["c"]));
    }

    [Fact]
    public void Build_IsRefused_WhenTheCapsuleChangedWhileReading_AndLeavesNothingBehind()
    {
        FakeCapsule.Write(_dir["c"], 1, null, ("A", [new(1, "x", "one")]));
        var snapshot = CapsuleReader.Snapshot(_dir["c"]);

        var ex = Assert.Throws<CapsuleChangingException>(() =>
            IndexBuilder.EnsureCurrent(snapshot, _dir["cache"], beforeCommit: () => FakeCapsule.Write(_dir["c"], 2, null, ("A", []))));

        Assert.Empty(Directory.GetFiles(_dir["cache"]));
        Assert.IsAssignableFrom<CapsuleException>(ex);
    }

    [Fact]
    public void CacheFolder_ThatAlreadyExists_BecomesPrivate()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Directory.CreateDirectory(_dir["cache"]);
        File.SetUnixFileMode(_dir["cache"], (UnixFileMode)0b111_101_101);
        FakeCapsule.Write(_dir["c"], 1, null, ("A", []));

        IndexBuilder.EnsureCurrent(CapsuleReader.Snapshot(_dir["c"]), _dir["cache"]);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(_dir["cache"]));
    }
}
