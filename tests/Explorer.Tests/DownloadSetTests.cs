using FacebookArchive.Import;

namespace FacebookArchive.Tests;

public sealed class DownloadSetTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private string Zip(string name, params (string, string)[] entries) => TestZip.Create(_dir[name], entries);

    private static string Text(Entry entry)
    {
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    [Fact]
    public void Union_OfZipAndFolder_ListsAll()
    {
        var zip = Zip("a.zip", ("x/one.txt", "1"));
        Directory.CreateDirectory(_dir["folder/y"]);
        File.WriteAllText(_dir["folder/y/two.txt"], "22");

        using var set = DownloadSet.Open([zip, _dir["folder"]]);

        Assert.Equal(["x/one.txt", "y/two.txt"], set.Entries.Select(e => e.Path));
        Assert.Equal("22", Text(set.Entries[1]));
    }

    [Fact]
    public void Find_ResolvesInsideWrapperFolder()
    {
        using var set = DownloadSet.Open([Zip("a.zip", ("wrap/messages/a.txt", "1"))]);

        Assert.NotNull(set.Find("messages/a.txt"));
        Assert.Null(set.Find("ssages/a.txt"));
    }

    [Fact]
    public void Find_PrefersBaseDir()
    {
        using var set = DownloadSet.Open([Zip("a.zip", ("media/x", "root"), ("d/media/x", "own!!"))]);

        Assert.Equal("own!!", Text(set.Find("./media/x", "d")!));
    }

    [Fact]
    public void Find_AmbiguousSuffix_IsNotGuessed()
    {
        using var set = DownloadSet.Open([Zip("a.zip", ("a/media/x", "1"), ("b/media/x", "22"))]);

        Assert.Null(set.Find("media/x"));
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("/etc/passwd")]
    [InlineData("https://example.invalid/a.png")]
    public void Find_Rejects(string reference)
    {
        using var set = DownloadSet.Open([Zip("a.zip", ("x", "1"), ("a.png", "1"))]);

        Assert.Null(set.Find(reference));
    }

    [Fact]
    public void HostileEntryNames_AreSkippedAndCounted()
    {
        using var set = DownloadSet.Open([Zip("a.zip", ("../evil", "1"), ("/abs", "1"), ("ok", "1"))]);

        Assert.Equal("ok", Assert.Single(set.Entries).Path);
        Assert.Equal(2, set.SkippedEntries);
    }

    [Fact]
    public void SymlinkInFolder_IsSkipped()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Directory.CreateDirectory(_dir["folder"]);
        File.WriteAllText(_dir["secret"], "s");
        File.CreateSymbolicLink(_dir["folder/link"], _dir["secret"]);

        using var set = DownloadSet.Open([_dir["folder"]]);

        Assert.Empty(set.Entries);
        Assert.Equal(1, set.SkippedEntries);
    }

    [Fact]
    public void TruncatedZip_Throws()
    {
        var zip = Zip("a.zip", ("x", new string('a', 4000)));
        var bytes = File.ReadAllBytes(zip);
        File.WriteAllBytes(zip, bytes[..(bytes.Length / 2)]);

        Assert.Throws<InvalidDataException>(() => DownloadSet.Open([zip]));
    }

    [Fact]
    public void EntryLargerThanDeclared_NeverYieldsMore()
    {
        var zip = Zip("a.zip", ("x", new string('a', 4000)));
        var bytes = File.ReadAllBytes(zip);
        var header = bytes.AsSpan().IndexOf("PK\u0001\u0002"u8);
        BitConverter.TryWriteBytes(bytes.AsSpan(header + 24), 10u); // declared uncompressed size
        File.WriteAllBytes(zip, bytes);
        using var set = DownloadSet.Open([zip]);
        var entry = Assert.Single(set.Entries);
        var target = new MemoryStream();

        var failed = Record.Exception(() =>
        {
            using var stream = entry.Open();
            stream.CopyTo(target);
        });

        Assert.True(failed is InvalidDataException || target.Length <= 10, $"yielded {target.Length} bytes");
    }
}
