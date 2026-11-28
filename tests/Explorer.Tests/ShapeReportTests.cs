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
}
