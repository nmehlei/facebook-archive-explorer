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

public sealed class ViewerApiTests : IAsyncDisposable
{
    private const string Token = "test-token";
    private readonly TempDir _dir = new();
    private readonly List<WebApplication> _apps = [];

    private AppPaths Paths => new(_dir["settings"], _dir["downloads"], _dir["suggested"], _dir["cache"]);

    public async ValueTask DisposeAsync()
    {
        foreach (var app in _apps)
        {
            await app.DisposeAsync();
        }
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    private async Task<HttpClient> Start(string? capsule, bool token = true, Func<string, long>? free = null)
    {
        var app = ExplorerHost.Create(Paths, Token, 0, capsule, free ?? Disk.Plenty);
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

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private string Capsule(int generation = 1, string? owner = "me")
    {
        FakeCapsule.Write(_dir["c"], generation, owner, ("Crew", [
            new(1000, "me", "Grüße aus Köln", [new { kind = "photo", @ref = "p", mediaPath = "media/ab/x.png", bytes = 8 }]),
            new(2000, "you", "reply"),
        ]));
        Directory.CreateDirectory(_dir["c/media/ab"]);
        File.WriteAllBytes(_dir["c/media/ab/x.png"], Png);
        File.WriteAllText(_dir["c/media/ab/evil.html"], "<script>alert(1)</script>");
        File.WriteAllText(_dir["c/media/ab/evil.svg"], "<svg onload='alert(1)'/>");
        File.WriteAllText(_dir["c/secret.txt"], "secret");
        File.CreateSymbolicLink(_dir["c/media/ab/link.png"], _dir["c/secret.txt"]);
        return _dir["c"];
    }

    [Fact]
    public async Task Preferences_DefaultToAutomatic_AreKeptAcrossStarts_AndRefuseOtherValues()
    {
        var client = await Start(null); // no capsule needed

        var before = await client.GetFromJsonAsync<JsonElement>("/api/preferences");
        var saved = await client.PutAsJsonAsync("/api/preferences", new { theme = "dark", language = "de", dates = "de-DE" });
        var refused = new[]
        {
            await client.PutAsJsonAsync("/api/preferences", new { theme = "pink", language = "de", dates = "auto" }),
            await client.PutAsJsonAsync("/api/preferences", new { theme = "dark", language = "pt", dates = "auto" }),
            await client.PutAsJsonAsync("/api/preferences", new { theme = "dark", language = "de", dates = "<x>" }),
        };
        var after = await (await Start(null)).GetFromJsonAsync<JsonElement>("/api/preferences");

        Assert.Equal("auto", before.GetProperty("theme").GetString());
        Assert.Equal(JsonValueKind.Null, before.GetProperty("language").ValueKind);
        Assert.Equal("auto", before.GetProperty("dates").GetString());
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.All(refused, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Equal(("dark", "de", "de-DE"),
            (after.GetProperty("theme").GetString(), after.GetProperty("language").GetString(), after.GetProperty("dates").GetString()));
        Assert.Equal(HttpStatusCode.Unauthorized, (await (await Start(null, token: false)).GetAsync("/api/preferences")).StatusCode);
    }

    [Fact]
    public async Task Design_DefaultsToModern_IsKept_AndRefusesOtherValues()
    {
        var client = await Start(null);

        var before = await client.GetFromJsonAsync<JsonElement>("/api/preferences");
        var old = await client.PutAsJsonAsync("/api/preferences", new { theme = "dark", language = "de", dates = "auto" }); // no design: a page from before
        var kept = await client.GetFromJsonAsync<JsonElement>("/api/preferences");
        var saved = await client.PutAsJsonAsync("/api/preferences", new { theme = "auto", language = (string?)null, dates = "auto", design = "retro" });
        var refused = await client.PutAsJsonAsync("/api/preferences", new { theme = "auto", language = (string?)null, dates = "auto", design = "neon" });
        var after = await (await Start(null)).GetFromJsonAsync<JsonElement>("/api/preferences");

        Assert.Equal("modern", before.GetProperty("design").GetString());
        Assert.Equal(HttpStatusCode.OK, old.StatusCode);
        Assert.Equal("modern", kept.GetProperty("design").GetString());
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("retro", after.GetProperty("design").GetString());
    }

    [Theory]
    [InlineData("en", HttpStatusCode.OK)]
    [InlineData("de", HttpStatusCode.OK)]
    [InlineData("es", HttpStatusCode.OK)]
    [InlineData("fr", HttpStatusCode.OK)]
    [InlineData("it", HttpStatusCode.OK)]
    [InlineData("nl", HttpStatusCode.OK)]
    [InlineData("pt", HttpStatusCode.BadRequest)]
    public async Task Stores_only_the_languages_the_page_has(string language, HttpStatusCode expected)
    {
        var client = await Start(null);

        var response = await client.PutAsJsonAsync("/api/preferences", new { theme = "auto", language, dates = "auto", design = "modern" });

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("")] // written before the design existed
    [InlineData(",\"design\":null")]
    public async Task SettingsFileFromBeforeTheDesign_ReadsAsModern_AndKeepsTheOtherChoices(string design)
    {
        Directory.CreateDirectory(Paths.SettingsDirectory);
        File.WriteAllText(Path.Combine(Paths.SettingsDirectory, "settings.json"),
            "{\"capsule\":null,\"me\":null,\"preferences\":{\"theme\":\"dark\",\"language\":\"de\",\"dates\":\"de-DE\"" + design + "}}");

        var read = await (await Start(null)).GetFromJsonAsync<JsonElement>("/api/preferences");

        Assert.Equal(("dark", "de", "de-DE", "modern"),
            (read.GetProperty("theme").GetString(), read.GetProperty("language").GetString(), read.GetProperty("dates").GetString(), read.GetProperty("design").GetString()));
    }

    [Fact]
    public async Task Viewer_NeedsTheToken_ForApiAndMedia()
    {
        var client = await Start(Capsule(), token: false);

        foreach (var url in new[] { "/api/chats", "/api/search?q=a", "/api/people", "/media/ab/x.png" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync("/api/me", new { name = "you" })).StatusCode);
    }

    [Fact]
    public async Task Chats_MessagesAndSearch_Work_AndUmlautsAreFound()
    {
        var client = await Start(Capsule());

        var chats = await client.GetFromJsonAsync<JsonElement>("/api/chats");
        var id = chats[0].GetProperty("id").GetInt64();
        var messages = await client.GetFromJsonAsync<JsonElement>($"/api/chats/{id}/messages");
        var search = await client.GetFromJsonAsync<JsonElement>("/api/search?q=koln");

        Assert.Equal("Crew", chats[0].GetProperty("title").GetString());
        Assert.Equal(2, messages.GetProperty("items").GetArrayLength());
        Assert.True(messages.GetProperty("items")[0].GetProperty("mine").GetBoolean());
        Assert.Equal(1, search.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("%22")]
    [InlineData("*")]
    [InlineData("NEAR%28")]
    [InlineData("-a")]
    [InlineData("")]
    public async Task Search_OddInput_NeverFails(string q)
    {
        var client = await Start(Capsule());
        var id = (await client.GetFromJsonAsync<JsonElement>("/api/chats"))[0].GetProperty("id").GetInt64();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/search?q={q}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/chats/{id}/search?q={q}")).StatusCode);
    }

    [Fact]
    public async Task Media_ImagesInline_HtmlAndSvgOnlyAsDownloads()
    {
        var client = await Start(Capsule());

        var png = await client.GetAsync("/media/ab/x.png");
        var html = await client.GetAsync("/media/ab/evil.html");
        var svg = await client.GetAsync("/media/ab/evil.svg");

        Assert.Equal("image/png", png.Content.Headers.ContentType!.MediaType);
        Assert.Null(png.Content.Headers.ContentDisposition?.DispositionType is "attachment" ? "x" : null);
        foreach (var r in new[] { html, svg })
        {
            Assert.Equal("application/octet-stream", r.Content.Headers.ContentType!.MediaType);
            Assert.Equal("attachment", r.Content.Headers.ContentDisposition!.DispositionType);
        }
    }

    [Fact]
    public async Task Media_RefusesSymlinksOutsideMissingAndTraversal()
    {
        var root = Capsule();
        var files = new MediaFiles(root);

        Assert.Null(files.Resolve("ab/link.png"));
        Assert.Null(files.Resolve("../secret.txt"));
        Assert.Null(files.Resolve("ab/../../secret.txt"));
        Assert.Null(files.Resolve("/etc/passwd"));
        Assert.Null(files.Resolve("ab/x.png\0"));
        Assert.Null(files.Resolve("C:/x"));
        Assert.Null(files.Resolve("ab/none.png"));
        Assert.NotNull(files.Resolve("ab/x.png"));
        var client = await Start(root);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/ab/link.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/%2e%2e/secret.txt")).StatusCode);
    }

    [Fact]
    public async Task Reads_Answer409_WhileAJobRuns_AndNoCapsuleIs400()
    {
        var none = await Start(null);
        Assert.Equal(HttpStatusCode.BadRequest, (await none.GetAsync("/api/chats")).StatusCode);

        var downloads = MetaDownloadWriter.Write(_dir["dl"]);
        using var gate = new ManualResetEventSlim();
        var client = await Start(_dir["real"], free: _ =>
        {
            gate.Wait(TimeSpan.FromSeconds(30)); // holds the import until the test has asked its question
            return long.MaxValue;
        });
        await client.PostAsJsonAsync("/api/capsule", new { path = _dir["real"] });
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/import", new { paths = downloads })).StatusCode);

        var during = await client.GetAsync("/api/chats");
        gate.Set();
        for (var i = 0; i < 400 && (await client.GetFromJsonAsync<JsonElement>("/api/state")).GetProperty("job").GetProperty("state").GetString() == "running"; i++)
        {
            await Task.Delay(50);
        }
        var after = await client.GetFromJsonAsync<JsonElement>("/api/chats");

        Assert.Equal(HttpStatusCode.Conflict, during.StatusCode);
        Assert.Equal(3, after.GetArrayLength());
    }

    [Fact]
    public async Task Index_RebuildsAfterTheCapsuleChanges()
    {
        var root = Capsule();
        var client = await Start(root);
        Assert.Equal(1, (await client.GetFromJsonAsync<JsonElement>("/api/chats")).GetArrayLength());

        FakeCapsule.Write(root, 2, "me", ("Crew", [new(1, "me", "a")]), ("Second", [new(2, "me", "b")]));

        Assert.Equal(2, (await client.GetFromJsonAsync<JsonElement>("/api/chats")).GetArrayLength());
    }

    [Fact]
    public async Task Me_Persists_AndSetsMine_WhenNoOwnerIsKnown()
    {
        var root = Capsule(owner: null);
        var client = await Start(root);
        var id = (await client.GetFromJsonAsync<JsonElement>("/api/chats"))[0].GetProperty("id").GetInt64();

        var unknown = await client.GetFromJsonAsync<JsonElement>("/api/me");
        var people = await client.GetFromJsonAsync<JsonElement>("/api/people");
        var before = await client.GetFromJsonAsync<JsonElement>($"/api/chats/{id}/messages");
        var put = await client.PutAsJsonAsync("/api/me", new { name = "you" });
        var after = await client.GetFromJsonAsync<JsonElement>($"/api/chats/{id}/messages");
        var again = await Start(root); // a new start remembers it
        var remembered = await again.GetFromJsonAsync<JsonElement>($"/api/chats/{id}/messages");

        Assert.Equal(JsonValueKind.Null, unknown.GetProperty("name").ValueKind);
        Assert.Equal("you", (await client.GetFromJsonAsync<JsonElement>("/api/me")).GetProperty("name").GetString());
        Assert.Equal(2, people.GetArrayLength());
        Assert.False(before.GetProperty("items")[0].GetProperty("mine").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.True(after.GetProperty("items")[1].GetProperty("mine").GetBoolean());
        Assert.True(remembered.GetProperty("items")[1].GetProperty("mine").GetBoolean());
    }

    [Fact]
    public async Task UnknownCursor_Answers404_NotSomeOtherPage()
    {
        var client = await Start(Capsule());
        var id = (await client.GetFromJsonAsync<JsonElement>("/api/chats"))[0].GetProperty("id").GetInt64();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/chats/{id}/messages?before=999999")).StatusCode);
    }

    [Fact]
    public async Task State_CarriesTheGeneration_SoThePageCanDropStaleIds()
    {
        var root = Capsule();
        var client = await Start(root);
        await client.PostAsJsonAsync("/api/capsule", new { path = root });

        // a hand-made capsule has no import list, so only check that the field is there after a real import
        var downloads = MetaDownloadWriter.Write(_dir["dl"]);
        var real = await Start(_dir["real"]);
        await real.PostAsJsonAsync("/api/capsule", new { path = _dir["real"] });
        await real.PostAsJsonAsync("/api/import", new { paths = downloads });
        JsonElement state = default;
        for (var i = 0; i < 200; i++)
        {
            state = await real.GetFromJsonAsync<JsonElement>("/api/state");
            if (state.GetProperty("job").GetProperty("state").GetString() != "running") { break; }
            await Task.Delay(50);
        }

        Assert.True(state.GetProperty("capsule").GetProperty("generation").GetInt32() >= 1);
    }

    [Fact]
    public async Task AJob_WaitsForReadsThatAreAlreadyRunning()
    {
        var downloads = MetaDownloadWriter.Write(_dir["dl"]);
        var state = new AppState(Paths, _dir["real"], Disk.Plenty);
        state.Choose(_dir["real"]);
        state.StartImport([downloads[2]]); // the encrypted download alone
        await Finished(state);
        var before = File.ReadAllText(_dir["real/capsule.json"]);

        string? during = null;
        state.Read(q =>
        {
            state.StartImport([downloads[0], downloads[1]]); // starts while this read is still going
            Thread.Sleep(400);
            during = File.ReadAllText(_dir["real/capsule.json"]);
            return 0;
        });
        await Finished(state);

        Assert.Equal(before, during);
        Assert.NotEqual(before, File.ReadAllText(_dir["real/capsule.json"]));
    }

    private static async Task Finished(AppState state)
    {
        for (var i = 0; i < 400 && state.Job.State == "running"; i++)
        {
            await Task.Delay(50);
        }
        Assert.Equal("done", state.Job.State);
    }
}
