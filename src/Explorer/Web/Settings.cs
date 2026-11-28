using System.Text.Json;
using FacebookArchive.Capsule;

namespace FacebookArchive.Web;

/// <summary>The folders the app uses outside a capsule.</summary>
public sealed record AppPaths(string SettingsDirectory, string DownloadsDirectory, string SuggestedCapsule)
{
    public static AppPaths ForUser()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        return new(Path.Combine(data, "facebook-archive-explorer"), Path.Combine(home, "Downloads"), Path.Combine(home, "Facebook Capsule"));
    }
}

/// <summary>Remembers which capsule was open. Nothing else is stored outside the capsule.</summary>
internal static class Settings
{
    private sealed record File_(string? Capsule);

    private static string FileIn(AppPaths paths) => Path.Combine(paths.SettingsDirectory, "settings.json");

    public static string? ReadCapsule(AppPaths paths)
    {
        try
        {
            return File.Exists(FileIn(paths))
                ? JsonSerializer.Deserialize<File_>(File.ReadAllText(FileIn(paths)), CapsuleStore.Json)?.Capsule
                : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void RememberCapsule(AppPaths paths, string capsule)
    {
        try
        {
            CapsuleStore.CreatePrivateDirectory(paths.SettingsDirectory);
            AtomicFile.Write(FileIn(paths), JsonSerializer.Serialize(new File_(capsule), CapsuleStore.Json));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // convenience only
        }
    }
}
