using FacebookArchive.Import;

namespace FacebookArchive.Tests;

public sealed class MojibakeTests
{
    [Theory]
    [InlineData("GrÃ¼Ã\u009fe", "Grüße")]
    [InlineData("ð\u009f\u0091\u008d", "👍")]
    [InlineData("plain ascii", "plain ascii")]
    [InlineData("Grüße", "Grüße")] // already correct: lone Latin-1 bytes are invalid UTF-8
    [InlineData("日本 👍", "日本 👍")] // real Unicode untouched
    [InlineData("", "")]
    public void Repair(string input, string expected) => Assert.Equal(expected, Mojibake.Repair(input));
}
