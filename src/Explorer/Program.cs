using System.Reflection;
using FacebookArchive.Capsule;
using FacebookArchive.Cli;
using FacebookArchive.Web;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FacebookArchive;

public static class Program
{
    public const string Usage = """
        Usage: facebook-archive-explorer [capsule folder] [--port <n>] [--no-browser]
               facebook-archive-explorer <command> [options]

        Without a command it opens a page in your browser that leads you from downloading your data at Meta to a
        capsule with a second copy.

        Keeps your Facebook chats in a capsule folder that needs neither Facebook nor the internet.

          import <zip|folder>… --capsule <dir>   Add downloads to the capsule (created if needed).
          kit <kit.zip> --capsule <dir>        Keep the program itself in the capsule (needs SHA256SUMS beside it).
          check <capsule>                        Verify every file against its checksum.
          export <capsule> <target>              Write a verified copy, e.g. to a second disk.
          reread <capsule>                       Read the kept downloads again (after an update).
          shape <zip|folder>… --out <file>       Describe a download's structure without its content.
          --version   Print the version.
          --help      Show this help.
        """;

    public static Task<int> Main(string[] args) => RunAsync(args, Console.Out, Console.Error);

    /// <summary>Exit codes: 0 ok, 1 failed, 2 usage. Prints counts and masked paths only.</summary>
    public static Task<int> RunAsync(string[] args, TextWriter output, TextWriter error) => RunAsync(args, output, error, null);

    /// <param name="freeBytes">Free space of a folder's disk; null asks the system.</param>
    internal static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error, Func<string, long>? freeBytes)
    {
        switch (args.FirstOrDefault())
        {
            case "--version":
                await output.WriteLineAsync(Version());
                return 0;
            case "--help" or "-h":
                await output.WriteLineAsync(Usage);
                return 0;
        }
        try
        {
            if (Commands.Run(args, output, freeBytes) is { } code)
            {
                return code;
            }
        }
        catch (CapsuleException e)
        {
            await error.WriteLineAsync($"error: {e.Message}");
            return 1;
        }
        catch (Exception e)
        {
            // the type only: exception messages can contain file names, and those can name people
            await error.WriteLineAsync($"error: {e.GetType().Name} (run 'check' to verify the capsule)");
            return 1;
        }
        if (ParseUi(args) is { } ui)
        {
            return await ServeAsync(ui.Capsule, ui.Port, ui.NoBrowser, output, error);
        }
        await error.WriteLineAsync(Usage);
        return 2;
    }

    /// <summary>A capsule argument must look like a folder, so a mistyped command stays a usage error.</summary>
    internal static (string? Capsule, int Port, bool NoBrowser)? ParseUi(string[] args)
    {
        string? capsule = null;
        var port = 0;
        var noBrowser = false;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--no-browser")
            {
                noBrowser = true;
            }
            else if (args[i] == "--port")
            {
                if (++i >= args.Length || !int.TryParse(args[i], out port) || port is < 0 or > 65535)
                {
                    return null;
                }
            }
            else if (!args[i].StartsWith('-') && capsule is null && (Directory.Exists(args[i]) || args[i].AsSpan().IndexOfAny('/', '\\') >= 0))
            {
                capsule = args[i];
            }
            else
            {
                return null;
            }
        }
        return (capsule, port, noBrowser);
    }

    private static async Task<int> ServeAsync(string? capsule, int port, bool noBrowser, TextWriter output, TextWriter error)
    {
        var token = ExplorerHost.NewToken();
        var app = ExplorerHost.Create(AppPaths.ForUser(), token, port, capsule);
        try
        {
            await app.StartAsync();
        }
        catch (IOException)
        {
            await error.WriteLineAsync($"error: port {port} is already in use");
            return 1;
        }
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var url = $"{address.TrimEnd('/')}/?token={token}";
        await output.WriteLineAsync($"facebook-archive-explorer {Version()}");
        await output.WriteLineAsync($"open: {url}   (Ctrl+C to stop)");
        // on Linux a command line is readable by other users, and the link carries the key: open a private file instead
        using var redirect = !noBrowser && OperatingSystem.IsLinux() ? BrowserLauncher.WriteRedirect(url) : null;
        if (!noBrowser && !BrowserLauncher.TryOpen(redirect?.Path ?? url))
        {
            await output.WriteLineAsync("Could not open a browser — open the address above yourself.");
        }
        await app.WaitForShutdownAsync();
        return 0;
    }

    private static string Version() =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";
}
