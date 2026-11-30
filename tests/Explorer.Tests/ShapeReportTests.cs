using FacebookArchive.Import;

namespace FacebookArchive.Tests;

public sealed class ShapeReportTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private string Report()
    {
        using var set = DownloadSet.Open([TestZip.Create(_dir["Zaphod.zip"],
            ("Zaphod/messages/inbox/zaphod_42/message_1.json",
             """{"participants":[{"name":"Zaphod"}],"messages":[{"sender_name":"Zaphod","timestamp_ms":1,"zaphod":true},{"sender_name":"Zaphod","photos":[{"uri":"Zaphod/z.jpg"}],"content":"GrÃ¼"}]}"""),
            ("Zaphod/messages/inbox/zaphod_42/photos/zaphod.jpg", "x"),
            ("Zaphod.zaphod", "x"),
            ("broken_zaphod.json", "{Zaphod"))]);
        return ShapeReport.Create(set);
    }

    [Fact]
    public void PlantedNames_NeverAppear() => Assert.DoesNotContain("zaphod", Report(), StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void KnownKeys_TypesAndCounts_Appear()
    {
        var report = Report();

        Assert.Contains("<x>/messages/inbox/<x>/message_<n>.json", report);
        Assert.Contains("messages[].sender_name: string ×2", report);
        Assert.Contains("messages[].<x>: boolean ×1", report);
        Assert.Contains("mis-encoded strings: 1", report);
        Assert.Contains("unreadable: 1", report);
    }

    [Fact]
    public void FieldNames_SeenInARealDownload_AreShown()
    {
        using var set = DownloadSet.Open([TestZip.Create(_dir["real-shape.zip"],
            ("your_facebook_activity/messages/inbox/a_1/message_1.json",
             """{"joinable_mode":{"mode":1},"messages":[{"is_geoblocked_for_viewer":false,"is_unsent_image_by_messenger_kid_parent":false,"ip":"192.0.2.1","sticker":{"ai_stickers":[]}}]}"""))]);

        var report = ShapeReport.Create(set);

        Assert.Contains("joinable_mode.mode: number", report);
        Assert.Contains("messages[].is_geoblocked_for_viewer: boolean", report);
        Assert.Contains("messages[].is_unsent_image_by_messenger_kid_parent: boolean", report);
        Assert.Contains("messages[].ip: string", report);
        Assert.Contains("messages[].sticker.ai_stickers: array", report);
        Assert.DoesNotContain("192.0.2.1", report);
    }
}
