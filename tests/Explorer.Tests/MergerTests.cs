using System.Text.Json;
using FacebookArchive.Import;

namespace FacebookArchive.Tests;

public sealed class MergerTests
{
    private static Message Msg(long ts, string text = "hi", string sender = "A", bool unsent = false,
        Reaction[]? reactions = null, params Attachment[] attachments) =>
        new(ts, sender, text, null, unsent, null, null, reactions ?? [], attachments, new Dictionary<string, JsonElement>());

    private static Chat Regular(string key, params Message[] messages) =>
        new(SourceKind.Regular, key, "T", ["A", "B"], "inbox", "", messages);

    private static Chat E2ee(params Message[] messages) =>
        new(SourceKind.E2ee, null, "T", ["A", "B"], "e2ee", "", messages);

    private static IReadOnlyList<MergedChat> Merge(params Chat[] oneImportEach) =>
        Merger.Merge([.. oneImportEach.Select(c => (IReadOnlyList<Chat>)[c])]);

    [Fact]
    public void SameImportTwice_ChangesNothing()
    {
        var chat = Regular("k", Msg(1), Msg(2));

        var merged = Assert.Single(Merge(chat, chat));

        Assert.Equal("r:k", merged.Id);
        Assert.Equal([1L, 2L], merged.Messages.Select(m => m.TimestampMs));
    }

    [Fact]
    public void DeletedLater_IsKept() =>
        Assert.Equal(2, Assert.Single(Merge(Regular("k", Msg(1), Msg(2)), Regular("k", Msg(1)))).Messages.Count);

    [Fact]
    public void EditedText_KeepsBothVersions() =>
        Assert.Equal(["old", "new"],
            Assert.Single(Merge(Regular("k", Msg(1, "old")), Regular("k", Msg(1, "new")))).Messages.Select(m => m.Text));

    [Fact]
    public void UnsentLater_KeepsOriginalAndUnsent()
    {
        var messages = Assert.Single(Merge(Regular("k", Msg(1, "secret")), Regular("k", Msg(1, "", unsent: true)))).Messages;

        Assert.Equal(["secret", ""], messages.Select(m => m.Text));
    }

    [Fact]
    public void IdenticalMessages_KeepTheMaximumCount() =>
        Assert.Equal(3, Assert.Single(Merge(Regular("k", Msg(1), Msg(1)), Regular("k", Msg(1), Msg(1), Msg(1)))).Messages.Count);

    [Fact]
    public void LargerAttachment_Wins_AndPresentBeatsMissing()
    {
        Attachment Photo(string? path, long bytes) => new(AttachmentKind.Photo, "p.jpg", path, bytes);
        var older = Regular("k", Msg(1, attachments: [Photo("media/big", 900), Photo("media/only", 5)]));
        var newer = Regular("k", Msg(1, attachments: [Photo("media/small", 100), Photo(null, 0)]));

        var message = Assert.Single(Assert.Single(Merge(older, newer)).Messages);

        Assert.Equal(["media/big", "media/only"], message.Attachments.Select(a => a.MediaPath));
    }

    [Fact]
    public void Reactions_AreUnioned()
    {
        var merged = Merge(
            Regular("k", Msg(1, reactions: [new("A", "👍")])),
            Regular("k", Msg(1, reactions: [new("A", "👍"), new("B", "❤")])));

        Assert.Equal(2, merged[0].Messages[0].Reactions.Count);
    }

    [Fact]
    public void SameName_DifferentThreadKey_StaySeparate() =>
        Assert.Equal(2, Merge(Regular("t_1", Msg(1)), Regular("t_2", Msg(1))).Count);

    [Fact]
    public void E2ee_SharedMessage_Merges()
    {
        var merged = Assert.Single(Merge(E2ee(Msg(1), Msg(2)), E2ee(Msg(2), Msg(3))));

        Assert.Equal(3, merged.Messages.Count);
        Assert.StartsWith("e:", merged.Id, StringComparison.Ordinal);
    }

    [Fact]
    public void E2ee_SameNames_NoSharedMessage_StaySeparate()
    {
        var merged = Merge(E2ee(Msg(1)), E2ee(Msg(2)));

        Assert.Equal(2, merged.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Regular_And_E2ee_NeverMerge() => Assert.Equal(2, Merge(Regular("k", Msg(1)), E2ee(Msg(1))).Count);
}
