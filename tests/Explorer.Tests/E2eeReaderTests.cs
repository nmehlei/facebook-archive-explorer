using FacebookArchive.Import;

namespace FacebookArchive.Tests;

public sealed class E2eeReaderTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private (List<Chat> Chats, ImportCounts Counts) Read(params (string, string)[] entries)
    {
        using var set = DownloadSet.Open([TestZip.Create(_dir[Guid.NewGuid().ToString("N") + ".zip"], entries)]);
        var counts = new ImportCounts();
        return (E2eeReader.Read(set, counts).ToList(), counts);
    }

    private static string File(string message) =>
        $$"""{"participants":["Anna",{"name":"Ben"}],"threadName":"Anna_1","messages":[{{message}}]}""";

    [Fact]
    public void Reads_Thread_Messages_Media_Reactions()
    {
        var (chats, counts) = Read(("e2ee/Anna_1.json", File(
            """{"senderName":"Anna","text":"hi","timestamp":1700000000000,"type":"media","isUnsent":false,"media":[{"uri":"./media/a.jpg"},{"uri":"./media/b.bin"}],"reactions":[{"actor":"Ben","reaction":"👍"}],"isNew":1}""")));

        var chat = Assert.Single(chats);
        Assert.Equal((SourceKind.E2ee, null, "Anna_1", "e2ee"), (chat.Source, chat.Key, chat.Title, chat.BaseDir));
        Assert.Equal(["Anna", "Ben"], chat.Participants);
        var message = Assert.Single(chat.Messages);
        Assert.Equal("hi", message.Text);
        Assert.Equal([AttachmentKind.Photo, AttachmentKind.File], message.Attachments.Select(a => a.Kind));
        Assert.Equal(new Reaction("Ben", "👍"), Assert.Single(message.Reactions));
        Assert.Equal(1, counts.UnknownFields["isNew"]);
    }

    [Fact]
    public void Text_IsNotRepaired()
    {
        var (chats, _) = Read(("a.json", File("""{"senderName":"A","text":"Ã¼","timestamp":1700000000000}""")));

        Assert.Equal("Ã¼", chats[0].Messages[0].Text);
    }

    [Fact]
    public void UnrelatedJson_IsIgnored()
    {
        var (chats, counts) = Read(("settings.json", """{"theme":"dark"}"""), ("list.json", "[1]"));

        Assert.Empty(chats);
        Assert.Equal(0, counts.UnreadableFiles);
    }

    [Fact]
    public void RegularMessageFiles_AreNotE2ee()
    {
        var (chats, _) = Read(("messages/inbox/a_1/message_1.json",
            """{"participants":[{"name":"A"}],"messages":[{"sender_name":"A","timestamp_ms":1}]}"""));

        Assert.Empty(chats);
    }

    [Fact]
    public void SecondsTimestamps_AreConverted()
    {
        var (chats, _) = Read(("a.json", File("""{"senderName":"A","timestamp":1700000000}""")));

        Assert.Equal(1_700_000_000_000L, chats[0].Messages[0].TimestampMs);
    }
}
