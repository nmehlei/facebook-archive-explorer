using FacebookArchive.Capsule;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FacebookArchive.Web;

public sealed record CapsuleRequest(string? Path);

public sealed record GuideRequest(string? Step, bool Done);

public sealed record ImportRequest(string[]? Paths);

public sealed record ExportRequest(string? Target);

public sealed record KitRequest(string? Path);

internal static class Api
{
    public static void Map(IEndpointRouteBuilder app, AppState state, AppPaths paths, UiFiles ui)
    {
        app.MapGet("/api/state", () => Results.Json(new { suggested = paths.SuggestedCapsule, capsule = state.View(), job = state.Job }));

        app.MapPost("/api/capsule", (CapsuleRequest body) => Run(() => state.Choose(Required(body.Path))));

        app.MapPut("/api/guide", (GuideRequest body) => Run(() => state.Tick(Required(body.Step), body.Done)));

        app.MapPost("/api/import", (ImportRequest body) => Run(() =>
            state.StartImport(body.Paths is { Length: > 0 } inputs ? inputs : throw new CapsuleException("choose at least one file")),
            StatusCodes.Status202Accepted));

        app.MapPost("/api/export", (ExportRequest body) => Run(() => state.StartExport(Required(body.Target)), StatusCodes.Status202Accepted));

        app.MapPost("/api/kit", (KitRequest body) => Run(() => state.StartKit(Required(body.Path)), StatusCodes.Status202Accepted));

        app.MapPost("/api/check", () => Run(state.StartCheck, StatusCodes.Status202Accepted));

        app.MapGet("/api/preferences", () => Results.Json(Settings.ReadPreferences(paths)));

        app.MapPut("/api/preferences", (Preferences body) =>
        {
            if (!body.Valid)
            {
                return Results.Json(new { error = "unknown setting" }, statusCode: StatusCodes.Status400BadRequest);
            }
            Settings.RememberPreferences(paths, body);
            return Results.Json(new { ok = true });
        });

        ViewerApi.Map(app, state);

        app.MapGet("/api/browse", (string? dir) => Browse(dir, paths));

        // "{**path}" so files with an extension (.js, .css) reach the UI too
        app.MapFallback("{**path}", (HttpContext context) =>
            context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/media") ? Results.NotFound() : ui.Serve(context.Request.Path.Value ?? "/"));
    }

    private static string Required(string? value) =>
        string.IsNullOrWhiteSpace(value) ? throw new CapsuleException("a value is missing") : Expand(value.Trim());

    /// <summary>People type "~/…" into path fields.</summary>
    private static string Expand(string value) =>
        value == "~" || value.StartsWith("~/", StringComparison.Ordinal)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + value[1..]
            : value;

    private static IResult Run(Action action, int success = StatusCodes.Status200OK)
    {
        try
        {
            action();
            return Results.Json(new { ok = true }, statusCode: success);
        }
        catch (BusyException)
        {
            return Results.Json(new { error = "another operation is still running" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (Exception e)
        {
            return Results.Json(new { error = AppState.Describe(e) }, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Folders and ZIP files only: a web page cannot hand the server a local path itself.</summary>
    private static IResult Browse(string? dir, AppPaths paths)
    {
        var start = !string.IsNullOrEmpty(dir) ? dir
            : Directory.Exists(paths.DownloadsDirectory) ? paths.DownloadsDirectory
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        try
        {
            var folder = new DirectoryInfo(Path.GetFullPath(start));
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
            var entries = folder.EnumerateFileSystemInfos("*", options)
                .Where(e => !e.Name.StartsWith('.') && (e is DirectoryInfo || e.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(e => e is FileInfo)
                .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .Select(e => new { name = e.Name, path = e.FullName, folder = e is DirectoryInfo, bytes = (e as FileInfo)?.Length ?? 0 })
                .ToList();
            return Results.Json(new { dir = folder.FullName, parent = folder.Parent?.FullName, entries });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Results.Json(new { error = "this folder cannot be read" }, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
