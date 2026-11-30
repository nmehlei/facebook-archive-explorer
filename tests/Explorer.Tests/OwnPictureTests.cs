using System.Text.Json;
using FacebookArchive.Capsule;

namespace FacebookArchive.Tests;

/// <summary>The only profile pictures in a download are the owner's own, in an album.</summary>
public sealed class OwnPictureTests : IDisposable
{
    private const string Posts = "your_facebook_activity/posts";
    private readonly TempDir _dir = new();
    private readonly CapsuleStore _store;

    public OwnPictureTests() => _store = CapsuleStore.OpenOrCreate(_dir["capsule"]);

    public void Dispose()
    {
        _store.Dispose();
        _dir.Dispose();
    }

    private static (string, string) Album(int number, string name, params (string File, long Created)[] photos) =>
        ($"{Posts}/album/{number}.json", JsonSerializer.Serialize(new
        {
            name,
            photos = photos.Select(p => new { uri = $"{Posts}/media/a/{p.File}", creation_timestamp = p.Created }),
        }));

    private string? PictureAfterImport(params (string, string)[] extra)
    {
        var zip = TestZip.Create(_dir[$"{Guid.NewGuid():N}.zip"],
        [
            ("your_facebook_activity/messages/inbox/anna_1/message_1.json",
             """{"participants":[{"name":"Anna"}],"title":"Anna","messages":[{"sender_name":"Anna","timestamp_ms":1}]}"""),
            .. extra,
        ]);
        new Importer(_store, Disk.Plenty).Import([zip]);
        using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(_store.Root, "data", "index.json")));
        return index.RootElement.TryGetProperty("ownerPicture", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
    }

    [Theory]
    [InlineData("Profile pictures")]
    [InlineData("Profilbilder")]
    public void TheNewestPictureOfTheProfileAlbum_IsKeptInTheCapsule(string album)
    {
        var picture = PictureAfterImport(
            Album(0, "Holiday", ("beach.jpg", 900)),
            Album(1, album, ("old.jpg", 100), ("new.jpg", 200), ("gone.jpg", 300)),
            ($"{Posts}/media/a/beach.jpg", "beach"), ($"{Posts}/media/a/old.jpg", "old"), ($"{Posts}/media/a/new.jpg", "new"));

        Assert.NotNull(picture);
        Assert.StartsWith("media/", picture);
        // the newest one that is really there
        Assert.Equal("new", File.ReadAllText(Path.Combine(_store.Root, picture)));
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void TheOwnPicture_SurvivesReadingAgain()
    {
        var picture = PictureAfterImport(Album(0, "Profile pictures", ("me.jpg", 1)), ($"{Posts}/media/a/me.jpg", "me"));

        new Importer(_store, Disk.Plenty).Rebuild(); // also removes media nothing refers to

        Assert.True(File.Exists(Path.Combine(_store.Root, picture!)));
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void ReadingAgain_BringsTheFormatDescriptionUpToDate()
    {
        PictureAfterImport();
        var file = Path.Combine(_store.Root, "FORMAT.md");
        var current = File.ReadAllText(file);
        File.WriteAllText(file, "written by an older version");
        _store.RefreshChecksums();

        new Importer(_store, Disk.Plenty).Rebuild();

        Assert.Equal(current, File.ReadAllText(file));
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void WithoutAProfileAlbum_ThereIsNoPicture() =>
        Assert.Null(PictureAfterImport(Album(0, "Holiday", ("beach.jpg", 900)), ($"{Posts}/media/a/beach.jpg", "beach")));
}
