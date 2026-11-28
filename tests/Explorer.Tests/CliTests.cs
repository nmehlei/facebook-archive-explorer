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
