using FacebookArchive.Demo;

namespace FacebookArchive.Tests;

public sealed class EndToEndTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private static async Task<(int Code, string Out, string Err)> Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = await Program.RunAsync(args, output, error, Disk.Plenty);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public async Task EndToEnd_Import_Check_Export_Reread_Shape()
    {
        var downloads = MetaDownloadWriter.Write(_dir["downloads"]);

        var import = await Run(["import", .. downloads, "--capsule", _dir["capsule"]]);
        var check = await Run("check", _dir["capsule"]);
        var export = await Run("export", _dir["capsule"], _dir["copy"]);
        var again = await Run(["import", .. downloads, "--capsule", _dir["capsule"]]);
        var reread = await Run("reread", _dir["capsule"]);
        var shape = await Run(["shape", .. downloads, "--out", _dir["shape.txt"]]);

        Assert.Equal([0, 0, 0, 0, 0, 0], [import.Code, check.Code, export.Code, again.Code, reread.Code, shape.Code]);
        Assert.Contains("chats: 3", import.Out);
        Assert.Contains("1 missing", import.Out);
        Assert.Contains("not encrypted", import.Out);
        Assert.Contains("already in the capsule", again.Out);
        var everything = string.Concat(import.Out, check.Out, export.Out, reread.Out, shape.Out, File.ReadAllText(_dir["shape.txt"]));
        foreach (var secret in new[] { "Mara", "Jörg", "Kim", "Lighthouse", "lighthouse" })
        {
            Assert.DoesNotContain(secret, everything.Replace(_dir.Path, ""), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Check_OfADamagedCapsule_Fails_WithoutNamesFromDownloads()
    {
        File.WriteAllText(_dir["Zaphod.json"], "");
        var zip = TestZip.Create(_dir["Zaphod.zip"], ("a.json", "{}"));
        await Run("import", zip, "--capsule", _dir["capsule"]);
        var original = Directory.GetFiles(_dir["capsule"], "Zaphod.zip", SearchOption.AllDirectories).Single();
        File.AppendAllText(original, "x");
        File.WriteAllText(_dir["capsule/Zaphod.txt"], "x");

        var check = await Run("check", _dir["capsule"]);

        Assert.Equal(1, check.Code);
        Assert.Contains("damaged: 1", check.Out);
        Assert.Contains("originals/0001-", check.Out);
        Assert.DoesNotContain("Zaphod.zip", check.Out);
        Assert.DoesNotContain("Zaphod.txt", check.Out);
    }

    [Fact]
    public async Task Errors_DoNotLeakInputNames()
    {
        File.WriteAllText(_dir["Zaphod.zip"], "not a zip");

        var result = await Run("import", _dir["Zaphod.zip"], "--capsule", _dir["capsule"]);
        var missing = await Run("import", _dir["Zaphod-missing.zip"], "--capsule", _dir["capsule"]);

        Assert.Equal((1, 1), (result.Code, missing.Code));
        Assert.DoesNotContain("Zaphod", result.Out + result.Err + missing.Out + missing.Err);
    }

    [Fact]
    public async Task Shape_RefusesToOverwrite()
    {
        var zip = TestZip.Create(_dir["a.zip"], ("a.json", "{}"));
        File.WriteAllText(_dir["out.txt"], "mine");

        Assert.Equal(1, (await Run("shape", zip, "--out", _dir["out.txt"])).Code);
        Assert.Equal("mine", File.ReadAllText(_dir["out.txt"]));
    }

    [Theory]
    [InlineData("import")]
    [InlineData("import", "a.zip")]
    [InlineData("import", "--capsule", "x")]
    [InlineData("check")]
    [InlineData("export", "x")]
    [InlineData("reread")]
    [InlineData("shape", "a.zip")]
    [InlineData("check", "x", "--bogus")]
    public async Task MissingOrUnknownArguments_AreUsageErrors(params string[] args) => Assert.Equal(2, (await Run(args)).Code);
}
