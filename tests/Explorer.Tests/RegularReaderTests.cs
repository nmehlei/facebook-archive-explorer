using FacebookArchive.Import;

namespace FacebookArchive.Tests;

public sealed class RegularReaderTests : IDisposable
{
    private const string Thread = "your_facebook_activity/messages/inbox/anna_1001";
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private (List<Chat> Chats, ImportCounts Counts) Read(params (string, string)[] entries)
    {
        using var set = DownloadSet.Open([TestZip.Create(_dir[Guid.NewGuid().ToString("N") + ".zip"], entries)]);
        var counts = new ImportCounts();
        return (RegularReader.Read(set, counts).ToList(), counts);
    }

    private static string File(string messages) =>
        $$"""{"participants":[{"name":"Anna"},{"name":"JÃ¶rg"}],"title":"Anna","messages":[{{messages}}]}""";

    private static string Msg(long ts, string extra = "") =>
        $$"""{"sender_name":"Anna","timestamp_ms":{{ts}},"type":"Generic"{{extra}}}""";

    private Message Single(string extra) =>
        Assert.Single(Assert.Single(Read(($"{Thread}/message_1.json", File(Msg(1000, extra)))).Chats).Messages);

    [Fact]
    public void SplitThread_IsOneChat_OldestFirst()
    {
        // Meta writes newest first, and message_1 is the newest part
        var (chats, _) = Read(
            ($"{Thread}/message_1.json", File($"{Msg(3000)},{Msg(2000)}")),
            ($"{Thread}/message_2.json", File(Msg(1000))));

        var chat = Assert.Single(chats);
        Assert.Equal("anna_1001", chat.Key);
        Assert.Equal("inbox", chat.Folder);
        Assert.Equal([1000L, 2000L, 3000L], chat.Messages.Select(m => m.TimestampMs));
        Assert.Equal(["Anna", "Jörg"], chat.Participants);
    }

    [Fact]
    public void Text_Names_AndReactions_AreRepaired()
    {
        var message = Single(""","content":"GrÃ¼Ã\u009fe","reactions":[{"reaction":"ð\u009f\u0091\u008d","actor":"JÃ¶rg"}]""");

        Assert.Equal("Grüße", message.Text);
        Assert.Equal(new Reaction("Jörg", "👍"), Assert.Single(message.Reactions));
    }

    [Fact]
    public void Attachments_CarryKindAndRef()
    {
        var message = Single(""","photos":[{"uri":"a/p.jpg"}],"sticker":{"uri":"a/s.png"}""");

        Assert.Equal(
            [new Attachment(AttachmentKind.Photo, "a/p.jpg"), new Attachment(AttachmentKind.Sticker, "a/s.png")],
            message.Attachments);
    }

    [Fact]
    public void ShareCallUnsent_AreRead()
    {
        var message = Single(""","share":{"link":"https://example.invalid","share_text":"t"},"call_duration":65,"is_unsent":true""");

        Assert.Equal(new Share("https://example.invalid", "t"), message.Share);
        Assert.Equal(65, message.CallSeconds);
        Assert.True(message.Unsent);
    }

    [Fact]
    public void UnknownFieldAndType_AreKeptAndCounted()
    {
        var (chats, counts) = Read(($"{Thread}/message_1.json",
            File("""{"sender_name":"Anna","timestamp_ms":1,"type":"Poll","is_geoblocked_for_viewer":false,"note":{"x":"Ã¼"}}""")));

        var message = Assert.Single(chats[0].Messages);
        Assert.False(message.Extra["is_geoblocked_for_viewer"].GetBoolean());
        Assert.Equal("ü", message.Extra["note"].GetProperty("x").GetString());
        Assert.Equal(1, counts.UnknownFields["is_geoblocked_for_viewer"]);
        Assert.Equal(1, counts.UnknownTypes["Poll"]);
    }

    [Fact]
    public void MessageWithoutTimestamp_IsCounted()
    {
        var (chats, counts) = Read(($"{Thread}/message_1.json", File($$"""{"sender_name":"Anna"},{{Msg(1)}}""")));

        Assert.Single(chats[0].Messages);
        Assert.Equal(1, counts.SkippedRecords);
    }

    [Fact]
    public void BrokenFile_IsCounted_OthersRead()
    {
        var (chats, counts) = Read(
            ("messages/inbox/broken_1/message_1.json", "{not json"),
            ($"{Thread}/message_1.json", File(Msg(1))));

        Assert.Single(chats);
        Assert.Equal(1, counts.UnreadableFiles);
    }

    [Fact]
    public void OwnerName_FromProfile()
    {
        using var set = DownloadSet.Open([TestZip.Create(_dir["p.zip"],
            ("personal_information/profile_information/profile_information.json",
             """{"profile_v2":{"name":{"full_name":"JÃ¶rg"}}}"""))]);

        Assert.Equal("Jörg", RegularReader.ReadOwnerName(set));
    }

    [Fact]
    public void HtmlDownload_IsDetected()
    {
        using var set = DownloadSet.Open([TestZip.Create(_dir["h.zip"], ($"{Thread}/message_1.html", "<html>"))]);

        Assert.True(RegularReader.IsHtmlDownload(set));
        Assert.Empty(RegularReader.Read(set, new ImportCounts()));
    }
}
