using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FacebookArchive.Demo;
using FacebookArchive.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace FacebookArchive.Tests;

public sealed class WebTests : IAsyncDisposable
{
    private const string Token = "test-token";
    private readonly TempDir _dir = new();
    private readonly List<WebApplication> _apps = [];

    private AppPaths Paths => new(_dir["settings"], _dir["downloads"], _dir["capsule"]);

    public async ValueTask DisposeAsync()
    {
        foreach (var app in _apps)
        {
            await app.DisposeAsync();
        }
        _dir.Dispose();
    }

    private async Task<HttpClient> Start(string? capsule = null, Func<string, long>? freeBytes = null, bool token = true)
    {
        var app = ExplorerHost.Create(Paths, Token, 0, capsule, freeBytes ?? Disk.Plenty);
        _apps.Add(app);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var client = new HttpClient { BaseAddress = new Uri(address) };
        if (token)
        {
            client.DefaultRequestHeaders.Add("X-Token", Token);
        }
        return client;
    }

    private static async Task<JsonElement> State(HttpClient client) => await client.GetFromJsonAsync<JsonElement>("/api/state");

    private static async Task<JsonElement> Finished(HttpClient client)
    {
        for (var i = 0; i < 200; i++)
        {
            var state = await State(client);
            if (state.GetProperty("job").GetProperty("state").GetString() != "running")
            {
                return state;
            }
            await Task.Delay(50);
        }
        throw new TimeoutException();
    }

    private static bool Step(JsonElement state, string id) => state.GetProperty("capsule").GetProperty("steps")
        .EnumerateArray().Single(s => s.GetProperty("id").GetString() == id).GetProperty("done").GetBoolean();

    [Theory]
    [InlineData(null)]
    [InlineData("wrong")]
    public async Task Api_NeedsTheToken(string? token)
    {
        var client = await Start(token: false);
        if (token is not null)
        {
            client.DefaultRequestHeaders.Add("X-Token", token);
        }

        var read = await client.GetAsync("/api/state");
        var write = await client.PostAsJsonAsync("/api/capsule", new { path = _dir["capsule"] });
        var browse = await client.GetAsync("/api/browse");

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized],
            [read.StatusCode, write.StatusCode, browse.StatusCode]);
        Assert.False(Directory.Exists(_dir["capsule"]));
    }

    [Fact]
    public async Task ForeignHostAndCrossSite_AreRejected_EvenWithTheToken()
    {
        var client = await Start();
        var foreign = new HttpRequestMessage(HttpMethod.Get, "/api/state");
        foreign.Headers.Host = "evil.example";
        var crossSite = new HttpRequestMessage(HttpMethod.Get, "/api/state");
        crossSite.Headers.Add("Sec-Fetch-Site", "cross-site");

        Assert.Equal(HttpStatusCode.MisdirectedRequest, (await client.SendAsync(foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(crossSite)).StatusCode);
    }

    [Fact]
    public async Task Pages_CarryAStrictContentSecurityPolicy()
    {
        var response = await (await Start()).GetAsync("/");

        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Guide_CreateImportCopy()
    {
        var downloads = MetaDownloadWriter.Write(_dir["downloads"]);
        var client = await Start();
        var before = await State(client);
        Assert.Equal(JsonValueKind.Null, before.GetProperty("capsule").ValueKind);
        Assert.Equal(_dir["capsule"], before.GetProperty("suggested").GetString());

        Assert.True((await client.PostAsJsonAsync("/api/capsule", new { path = _dir["capsule"] })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/import", new { paths = downloads })).StatusCode);
        var imported = await Finished(client);

        Assert.Equal("done", imported.GetProperty("job").GetProperty("state").GetString());
        Assert.True((await client.PutAsJsonAsync("/api/guide", new { step = "check-report", done = true })).IsSuccessStatusCode);
        imported = await State(client);
        Assert.Equal(3, imported.GetProperty("capsule").GetProperty("report").GetProperty("chats").GetInt32());
        Assert.True(Step(imported, "add-files") && Step(imported, "request-e2ee") && Step(imported, "check-report"));
        Assert.False(Step(imported, "second-copy"));

        await client.PostAsJsonAsync("/api/export", new { target = _dir["copy"] });
        Assert.True(Step(await Finished(client), "second-copy"));
        await client.PostAsync("/api/check", null);
        Assert.Equal("done", (await Finished(client)).GetProperty("job").GetProperty("state").GetString());

        // remembered for the next start
        var again = await State(await Start());
        Assert.Equal(_dir["capsule"], again.GetProperty("capsule").GetProperty("path").GetString());
    }

    [Fact]
    public async Task WhileAJobRuns_NothingElseStarts()
    {
        var downloads = MetaDownloadWriter.Write(_dir["downloads"]);
        using var release = new ManualResetEventSlim();
        var client = await Start(freeBytes: _ =>
        {
            release.Wait(TimeSpan.FromSeconds(20));
            return long.MaxValue;
        });
        await client.PostAsJsonAsync("/api/capsule", new { path = _dir["capsule"] });
        await client.PostAsJsonAsync("/api/import", new { paths = downloads });

        var second = await client.PostAsJsonAsync("/api/import", new { paths = downloads });
        var tick = await client.PutAsJsonAsync("/api/guide", new { step = "check-report", done = true });
        var other = await client.PostAsJsonAsync("/api/capsule", new { path = _dir["other"] });
        release.Set();
        await Finished(client);

        Assert.Equal([HttpStatusCode.Conflict, HttpStatusCode.Conflict, HttpStatusCode.Conflict],
            [second.StatusCode, tick.StatusCode, other.StatusCode]);
    }

    [Fact]
    public async Task FailedImport_ReportsWithoutNamesFromTheInput()
    {
        File.WriteAllText(_dir["Zaphod.zip"], "not a zip");
        var client = await Start();
        await client.PostAsJsonAsync("/api/capsule", new { path = _dir["capsule"] });

        await client.PostAsJsonAsync("/api/import", new { paths = new[] { _dir["Zaphod.zip"] } });
        var job = (await Finished(client)).GetProperty("job");

        Assert.Equal("failed", job.GetProperty("state").GetString());
        Assert.DoesNotContain("Zaphod", job.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Browse_ShowsFoldersAndZipsOnly()
    {
        Directory.CreateDirectory(_dir["downloads/sub"]);
        Directory.CreateDirectory(_dir["downloads/.hidden"]);
        File.WriteAllText(_dir["downloads/a.zip"], "x");
        File.WriteAllText(_dir["downloads/secret.txt"], "x");

        var listing = await (await Start()).GetFromJsonAsync<JsonElement>("/api/browse");

        Assert.Equal(["sub", "a.zip"], listing.GetProperty("entries").EnumerateArray().Select(e => e.GetProperty("name").GetString()));
        Assert.Equal(_dir.Path, listing.GetProperty("parent").GetString());
    }

    [Fact]
    public async Task MissingCapsule_IsReportedAndNotCreated()
    {
        var state = await State(await Start(capsule: _dir["unplugged/capsule"]));

        Assert.False(state.GetProperty("capsule").GetProperty("available").GetBoolean());
        Assert.False(Directory.Exists(_dir["unplugged"]));
    }

    [Fact]
    public async Task ChoosingAnUnrelatedFolder_IsRefused()
    {
        Directory.CreateDirectory(_dir["downloads"]);
        File.WriteAllText(_dir["downloads/x"], "x");

        var response = await (await Start()).PostAsJsonAsync("/api/capsule", new { path = _dir["downloads"] });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
