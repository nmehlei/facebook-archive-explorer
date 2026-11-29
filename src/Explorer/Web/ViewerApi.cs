using FacebookArchive.Capsule;
using FacebookArchive.Index;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FacebookArchive.Web;

public sealed record MeRequest(string? Name);

/// <summary>Read-only questions about the chats of the chosen capsule.</summary>
internal static class ViewerApi
{
    public static void Map(IEndpointRouteBuilder app, AppState state)
    {
        app.MapGet("/api/chats", (string? q) => Ask(() => state.Read(x => x.ListChats(q))));

        app.MapGet("/api/chats/{id:long}/messages", (long id, long? before, long? after, long? around, long? aroundTs, int? limit) =>
            Ask(() => state.Read(x => x.Messages(id, before, after, around, aroundTs, limit ?? 80))));

        app.MapGet("/api/chats/{id:long}/search", (long id, string? q) => Ask(() => state.Read(x => x.SearchInChat(id, q))));

        app.MapGet("/api/chats/{id:long}/timeline", (long id, int? tz) => Ask(() => state.Read(x => x.Timeline(id, tz ?? 0))));

        app.MapGet("/api/chats/{id:long}/media", (long id, int? offset) => Ask(() => state.Read(x => x.Media(id, offset ?? 0))));

        app.MapGet("/api/search", (string? q, long? chat, bool? mine, long? from, long? to, bool? media, int? offset) =>
            Ask(() =>
            {
                var (hits, total) = state.Read(x => x.Search(q, chat, mine, from, to, media, offset ?? 0));
                return new { hits, total };
            }));

        app.MapGet("/api/people", () => Ask(() => state.Read(x => x.People())));

        app.MapGet("/api/me", () => Ask(() =>
        {
            var (name, picture, owner) = state.Me();
            // the picture belongs to the download's owner, not to whoever was picked
            return new { name, picture = picture is not null && name == owner ? "/" + picture : null };
        }));

        app.MapPut("/api/me", (MeRequest body) => Ask(() =>
        {
            var name = body.Name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > 200)
            {
                throw new CapsuleException("a name is missing");
            }
            state.SetMe(name);
            return new { ok = true };
        }));

        app.MapGet("/media/{**path}", (string? path) =>
        {
            try
            {
                return state.Media().Serve(path);
            }
            catch (Exception e) when (e is BusyException or CapsuleException)
            {
                return Results.NotFound();
            }
        });
    }

    private static IResult Ask<T>(Func<T> question)
    {
        try
        {
            return Results.Json(question());
        }
        catch (Exception e) when (e is BusyException or CapsuleChangingException)
        {
            return Results.Json(new { error = "the capsule is being changed" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (CursorGoneException e)
        {
            return Results.Json(new { error = e.Message }, statusCode: StatusCodes.Status404NotFound);
        }
        catch (Exception e)
        {
            return Results.Json(new { error = AppState.Describe(e) }, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
