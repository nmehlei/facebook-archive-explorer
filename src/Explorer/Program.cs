using System.Reflection;
using FacebookArchive.Capsule;
using FacebookArchive.Cli;

namespace FacebookArchive;

public static class Program
{
    public const string Usage = """
        Usage: facebook-archive-explorer <command> [options]

        Keeps your Facebook chats in a capsule folder that needs neither Facebook nor the internet.

          import <zip|folder>… --capsule <dir>   Add downloads to the capsule (created if needed).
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
        await error.WriteLineAsync(Usage);
        return 2;
    }

    private static string Version() =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";
}
