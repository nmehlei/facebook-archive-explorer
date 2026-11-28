using System.Reflection;

namespace FacebookArchive;

public static class Program
{
    public const string Usage = """
        Usage: facebook-archive-explorer <command> [options]

          --version   Print the version.
          --help      Show this help.
        """;

    public static Task<int> Main(string[] args) => RunAsync(args, Console.Out, Console.Error);

    /// <summary>Exit codes: 0 ok, 1 failed, 2 usage. Prints counts and masked paths only.</summary>
    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error)
    {
        switch (args.FirstOrDefault())
        {
            case "--version":
                await output.WriteLineAsync(Version());
                return 0;
            case "--help" or "-h":
                await output.WriteLineAsync(Usage);
                return 0;
            default:
                await error.WriteLineAsync(Usage);
                return 2;
        }
    }

    private static string Version() =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";
}
