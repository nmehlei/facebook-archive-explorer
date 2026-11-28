using FacebookArchive.Index;
using Microsoft.Data.Sqlite;

namespace FacebookArchive.Tests;

public sealed class QueriesTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly List<SqliteConnection> _open = [];

    public void Dispose()
    {
        foreach (var c in _open)
        {
            c.Dispose();
        }
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    private Queries Open(string? owner, params (string Title, FakeCapsule.Msg[] Messages)[] chats)
    {
        FakeCapsule.Write(_dir["c"], 1, owner, chats);
        var path = IndexBuilder.EnsureCurrent(CapsuleReader.Snapshot(_dir["c"]), _dir["cache"]);
        var c = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
        c.Open();
        _open.Add(c);
        return new Queries(c, owner);
    }

    private static FakeCapsule.Msg[] Numbered(int n) =>
        Enumerable.Range(0, n).Select(i => new FakeCapsule.Msg(1_000_000 + i * 1000L, i % 2 == 0 ? "me" : "you", $"message {i}")).ToArray();

    [Fact]
    public void ListChats_FiltersByTitle_IgnoringCaseAndAccents()
    {
        var q = Open("me", ("Café Runde", Numbered(2)), ("Familie", Numbered(1)));

        Assert.Equal(2, q.ListChats(null).Count);
        Assert.Equal(["Café Runde"], q.ListChats("cafe").Select(c => c.Title));
        Assert.Empty(q.ListChats("%"));
    }

    [Fact]
    public void Messages_PageBeforeAfterAround_Stable()
    {
        var q = Open("me", ("A", Numbered(250)));
        var chat = q.ListChats(null).Single().Id;

        var latest = q.Messages(chat, null, null, null, null, 80);
        var older = q.Messages(chat, latest.Items[0].Id, null, null, null, 80);
        var newer = q.Messages(chat, null, older.Items[^1].Id, null, null, 80);
        var around = q.Messages(chat, null, null, null, 1_000_000 + 100 * 1000L, 80);

        Assert.Equal(80, latest.Items.Count);
        Assert.True(latest.HasMoreBefore);
        Assert.False(latest.HasMoreAfter);
        Assert.Equal("message 249", latest.Items[^1].Text);
        Assert.Equal("message 90", older.Items[0].Text);
        Assert.Equal("message 169", older.Items[^1].Text);
        Assert.Equal("message 170", newer.Items[0].Text);
        Assert.True(older.HasMoreAfter);
        Assert.Contains(around.Items, m => m.Text == "message 100");
        Assert.True(around.HasMoreBefore && around.HasMoreAfter);
        Assert.Equal(latest.Items.Select(m => m.Id).Order(), latest.Items.Select(m => m.Id));
    }

    [Fact]
    public void Messages_MarkMineByOwner_AndCarryAttachmentsAndShares()
    {
        var q = Open("me", ("A", [
            new(1000, "me", "hello", [new { kind = "photo", @ref = "x.jpg", mediaPath = "media/ab/abc.jpg", bytes = 3 }]),
            new(2000, "you", null, [new { kind = "photo", @ref = "https://example.invalid/a.jpg", bytes = 0 }]),
        ]));
        var items = q.Messages(q.ListChats(null).Single().Id, null, null, null, null, 80).Items;

        Assert.True(items[0].Mine);
        Assert.False(items[1].Mine);
        Assert.Equal("/media/ab/abc.jpg", items[0].Attachments.Single().Url);
        Assert.Null(items[1].Attachments.Single().Url);
        Assert.True(items[1].Attachments.Single().Remote);
    }

    [Theory]
    [InlineData("plain", 1)]
    [InlineData("pla", 1)]
    [InlineData("plain AND", 1)]
    [InlineData("AND", 1)]
    [InlineData("NEAR(", 1)]
    [InlineData("\"quote\"", 1)]
    [InlineData("-plain", 1)]
    [InlineData("quote*", 1)]
    [InlineData("nothere", 0)]
    [InlineData("col:umn", 0)]
    [InlineData("\"", 0)]
    [InlineData("   ", 0)]
    [InlineData("", 0)]
    public void Search_FtsSyntaxIsLiteral_AndStillFindsWhatIsThere(string text, int expected)
    {
        var q = Open("me", ("A", [new(1000, "me", "plain words and AND NEAR with a \"quote\" 😀")]));
        var chat = q.ListChats(null).Single().Id;

        Assert.Equal(expected, q.Search(text, null, null, null, null, null, 0).Total);
        Assert.Equal(expected, q.SearchInChat(chat, text).Count);
    }

    [Fact]
    public void Search_EmojiOnlyInputNeverFails()
    {
        var q = Open("me", ("A", [new(1000, "me", "hello 😀")]));

        Assert.True(q.Search("😀", null, null, null, null, null, 0).Total >= 0);
        Assert.Equal(1, q.Search("hello 😀", null, null, null, null, null, 0).Total);
    }

    [Fact]
    public void Messages_PagingWithDuplicateTimestamps_ShowsEveryMessageOnce()
    {
        var q = Open("me", ("A", Enumerable.Range(0, 7).Select(i => new FakeCapsule.Msg(5000, "me", $"same {i}")).ToArray()));
        var chat = q.ListChats(null).Single().Id;

        var seen = new List<string>();
        var page = q.Messages(chat, null, null, null, null, 3);
        seen.InsertRange(0, page.Items.Select(m => m.Text!));
        while (page.HasMoreBefore)
        {
            page = q.Messages(chat, page.Items[0].Id, null, null, null, 3);
            seen.InsertRange(0, page.Items.Select(m => m.Text!));
        }

        Assert.Equal(Enumerable.Range(0, 7).Select(i => $"same {i}"), seen);
    }

    [Fact]
    public void Messages_UnknownCursor_IsRefused_NotAnswerWithTheNewestPage()
    {
        var q = Open("me", ("A", Numbered(5)), ("B", Numbered(5)));
        var chats = q.ListChats(null);
        var other = q.Messages(chats[1].Id, null, null, null, null, 80).Items[0].Id;

        Assert.Throws<CursorGoneException>(() => q.Messages(chats[0].Id, 999_999, null, null, null, 80));
        Assert.Throws<CursorGoneException>(() => q.Messages(chats[0].Id, null, 999_999, null, null, 80));
        Assert.Throws<CursorGoneException>(() => q.Messages(chats[0].Id, null, null, 999_999, null, 80));
        Assert.Throws<CursorGoneException>(() => q.Messages(chats[0].Id, other, null, null, null, 80)); // another chat's message
    }

    [Fact]
    public void Search_FindsMojibakeRepairedTextAndPrefixes()
    {
        var q = Open("me", ("A", [new(1000, "me", "Grüße aus Köln"), new(2000, "you", "nothing")]));

        Assert.Single(q.Search("koln", null, null, null, null, null, 0).Hits);
        Assert.Single(q.Search("grü", null, null, null, null, null, 0).Hits);
        Assert.Empty(q.Search("berlin", null, null, null, null, null, 0).Hits);
    }

    [Fact]
    public void Search_FiltersMineDateMedia()
    {
        var q = Open("me", ("A", [
            new(1000, "me", "alpha one"),
            new(2000, "you", "alpha two"),
            new(3000, "you", "alpha three", [new { kind = "photo", @ref = "p", mediaPath = "media/aa/p.jpg", bytes = 1 }]),
        ]));

        Assert.Equal(1, q.Search("alpha", null, true, null, null, null, 0).Total);
        Assert.Equal(2, q.Search("alpha", null, false, null, null, null, 0).Total);
        Assert.Equal(2, q.Search("alpha", null, null, 2000, null, null, 0).Total);
        Assert.Equal(1, q.Search("alpha", null, null, null, 1500, null, 0).Total);
        Assert.Equal(1, q.Search("alpha", null, null, null, null, true, 0).Total);
        Assert.Equal("alpha three", q.Search("alpha", null, null, null, null, null, 0).Hits[0].Snippet.Replace("\u0001", "").Replace("\u0002", ""));
    }

    [Fact]
    public void Timeline_CountsPerDay_RespectsOffset()
    {
        // 2024-01-01 23:30 UTC and 2024-01-02 00:30 UTC
        var q = Open("me", ("A", [new(1704151800000, "me", "a"), new(1704155400000, "me", "b"), new(32503680000000, "me", "far future")]));
        var chat = q.ListChats(null).Single().Id;

        Assert.Equal([("2024-01-01", 1), ("2024-01-02", 1), ("3000-01-01", 1)], q.Timeline(chat, 0).Select(d => (d.Day, d.Count)));
        Assert.Equal([("2024-01-02", 2), ("3000-01-01", 1)], q.Timeline(chat, 60).Select(d => (d.Day, d.Count)));
    }

    [Fact]
    public void Media_ListsOnlyFilesThatArePresent()
    {
        var q = Open("me", ("A", [
            new(1000, "me", null, [new { kind = "photo", @ref = "a", mediaPath = "media/aa/a.jpg", bytes = 1 }, new { kind = "photo", @ref = "gone", bytes = 0 }]),
            new(2000, "me", null, [new { kind = "video", @ref = "v", mediaPath = "media/bb/v.mp4", bytes = 1 }]),
        ]));

        var page = q.Media(q.ListChats(null).Single().Id, 0);

        Assert.Equal(2, page.Total);
        Assert.Equal(["/media/bb/v.mp4", "/media/aa/a.jpg"], page.Items.Select(i => i.Url));
    }

    [Fact]
    public void People_AreListedByActivity()
    {
        var q = Open(null, ("A", [new(1, "x", "1"), new(2, "y", "2"), new(3, "y", "3")]));

        Assert.Equal(["y", "x"], q.People());
    }
}
