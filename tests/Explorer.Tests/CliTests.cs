namespace FacebookArchive.Tests;

public sealed class CliTests
{
    [Fact]
    public async Task Version_PrintsAndSucceeds()
    {
        var output = new StringWriter();

        Assert.Equal(0, await Program.RunAsync(["--version"], output, TextWriter.Null));
        Assert.Matches(@"^\d+\.\d+\.\d+", output.ToString().Trim());
    }

    [Fact]
    public async Task UnknownCommand_IsUsageError() =>
        Assert.Equal(2, await Program.RunAsync(["bogus"], TextWriter.Null, TextWriter.Null));
}

public sealed class UiArgumentTests
{
    [Fact]
    public void NoArguments_OrAFolder_OpenTheGuide()
    {
        Assert.Equal((null, 0, false), Program.ParseUi([]));
        Assert.Equal(("/x/capsule", 8123, true), Program.ParseUi(["/x/capsule", "--port", "8123", "--no-browser"]));
    }

    [Theory]
    [InlineData("bogus")]
    [InlineData("--port", "abc")]
    [InlineData("--listen", "0.0.0.0")]
    public void OtherArguments_DoNot(params string[] args) => Assert.Null(Program.ParseUi(args));
}
