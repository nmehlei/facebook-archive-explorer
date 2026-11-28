using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FacebookArchive.Web;

public static class ExplorerHost
{
    public static WebApplication Create(AppPaths paths, string token, int port = 0, string? capsule = null, Func<string, long>? freeBytes = null)
    {
        // No configuration from the working folder or the environment: either could open extra network ports.
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = Environments.Production,
        });
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders(); // framework logs could contain paths
        builder.WebHost.UseKestrel(k =>
        {
            k.AddServerHeader = false;
            k.Listen(IPAddress.Loopback, port);
        });

        var state = new AppState(paths, capsule, freeBytes);
        state.Recover();
        var ui = new UiFiles();
        var app = builder.Build();
        app.UseMiddleware<LocalOnly>((IReadOnlySet<string>)new HashSet<string>(LocalOnly.LoopbackNames, StringComparer.OrdinalIgnoreCase), false);
        app.UseMiddleware<SecurityHeaders>(ui);

        // The API reads folders and writes files: only the page opened from our own link may use it.
        var expected = Encoding.UTF8.GetBytes(token);
        app.Use(async (context, next) =>
        {
            if ((context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/media"))
                && !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(context.Request.Headers["X-Token"].ToString()), expected))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await next(context);
        });
        Api.Map(app, state, paths, ui);
        return app;
    }

    public static string NewToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
}
