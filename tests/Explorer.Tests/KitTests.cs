using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FacebookArchive.Capsule;
using FacebookArchive.Web;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace FacebookArchive.Tests;

/// <summary>The capsule kit: the app, its source and dependencies, kept inside the capsule.</summary>
public sealed class KitTests : IDisposable
{
    private const string Name = "facebook-archive-explorer-1.2.3-capsule-kit.zip";
    private readonly TempDir _dir = new();
    private readonly CapsuleStore _store;

    public KitTests() => _store = CapsuleStore.OpenOrCreate(_dir["capsule"]);

    public void Dispose()
    {
        _store.Dispose();
        _dir.Dispose();
    }

    private string In(string relative) => Path.Combine(_store.Root, relative);

    /// <summary>A kit and the release's checksum list next to it.</summary>
    private string Download(string content = "kit", string? listed = null, string name = Name)
    {
        var folder = Directory.CreateDirectory(_dir[Guid.NewGuid().ToString("N")]).FullName;
        var kit = TestZip.Create(Path.Combine(folder, name), ("REBUILD.md", content));
        var hash = listed ?? Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(kit)));
        File.WriteAllText(Path.Combine(folder, "SHA256SUMS"), $"{new string('0', 64)}  something-else.tar.gz\n{hash}  {name}\n");
        return kit;
    }

    private bool Add(string kit, Func<string, long>? free = null) => Kit.Add(_store, kit, free ?? Disk.Plenty);

    [Fact]
    public void AVerifiedKit_IsKeptWithInstructions_AndTravelsWithEveryCopy()
    {
        var kit = Download();

        Assert.True(Add(kit));

        Assert.Equal(File.ReadAllBytes(kit), File.ReadAllBytes(In($"app/{Name}")));
        Assert.Contains("REBUILD.md", File.ReadAllText(In("app/README.txt")));
        Assert.True(Checksums.Check(_store.Root).Ok);
        Assert.True(Exporter.Export(_store, _dir["copy"], Disk.Plenty).Ok);
        Assert.True(File.Exists(Path.Combine(_dir["copy"], "app", Name)));
    }

    [Fact]
    public void AddingItAgain_ChangesNothing_ButRepairsADamagedOne()
    {
        var kit = Download();
        Add(kit);

        Assert.False(Add(kit));

        File.WriteAllText(In($"app/{Name}"), "damaged");
        Assert.False(Checksums.Check(_store.Root).Ok);
        Assert.True(Add(kit));
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void ADamagedOrUnlistedDownload_IsRefused_AndNothingIsAdded()
    {
        var wrongHash = Download(listed: new string('a', 64));
        var noList = Download();
        File.Delete(Path.Combine(Path.GetDirectoryName(noList)!, "SHA256SUMS"));
        var notListed = Download();
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(notListed)!, "SHA256SUMS"), $"{new string('0', 64)}  other.zip\n");
        var wrongName = Download(name: "holiday-photos.zip");

        foreach (var kit in new[] { wrongHash, noList, notListed, wrongName })
        {
            Assert.Throws<CapsuleException>(() => Add(kit));
        }
        Assert.False(Directory.Exists(In("app")) && Directory.EnumerateFileSystemEntries(In("app")).Any());
        Assert.True(Checksums.Check(_store.Root).Ok);
    }

    [Fact]
    public void TooLittleSpace_IsRefused() => Assert.Throws<CapsuleException>(() => Add(Download(), _ => 10));

    [Fact]
    public void ACutOffCopy_IsRemovedWhenTheCapsuleIsOpenedAgain()
    {
        Directory.CreateDirectory(In("app"));
        File.WriteAllText(In($"app/{Name}.part"), "half");
        _store.Dispose();

        using var reopened = CapsuleStore.Open(_dir["capsule"]);

        Assert.False(File.Exists(In($"app/{Name}.part")));
    }

    [Fact]
    public async Task TheCommandAndThePage_AddTheKit()
    {
        _store.Dispose();
        var output = new StringWriter();
        Assert.Equal(0, await Program.RunAsync(["kit", Download(), "--capsule", _dir["capsule"]], output, output, Disk.Plenty));

        var app = ExplorerHost.Create(new AppPaths(_dir["settings"], _dir["downloads"], _dir["suggested"], _dir["cache"]), "t", 0, _dir["capsule"], Disk.Plenty);
        await using var _ = app;
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/kit", new { path = "x" })).StatusCode);
        client.DefaultRequestHeaders.Add("X-Token", "t");
        var second = Download("newer", name: "facebook-archive-explorer-1.3.0-capsule-kit.zip");

        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/kit", new { path = second })).StatusCode);
        JsonElement state;
        var tries = 0;
        do
        {
            await Task.Delay(50);
            state = await client.GetFromJsonAsync<JsonElement>("/api/state");
        }
        while (state.GetProperty("job").GetProperty("state").GetString() == "running" && ++tries < 200);

        Assert.Equal("done", state.GetProperty("job").GetProperty("state").GetString());
        Assert.Equal([Name, "facebook-archive-explorer-1.3.0-capsule-kit.zip"],
            state.GetProperty("capsule").GetProperty("kits").EnumerateArray().Select(k => k.GetString()));
    }
}
