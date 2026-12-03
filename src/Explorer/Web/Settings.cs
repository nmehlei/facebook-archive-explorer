using System.Text.Json;
using FacebookArchive.Capsule;

namespace FacebookArchive.Web;

/// <summary>The folders the app uses outside a capsule.</summary>
public sealed record AppPaths(string SettingsDirectory, string DownloadsDirectory, string SuggestedCapsule, string? CacheDirectory = null)
{
    public static AppPaths ForUser()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        return new(Path.Combine(data, "facebook-archive-explorer"), Path.Combine(home, "Downloads"), Path.Combine(home, "Facebook Capsule"));
    }
}

/// <summary>How the page looks. A null language follows the browser; "auto" dates follow the browser too; the design is "modern" or "retro".</summary>
public sealed record Preferences(string Theme = "auto", string? Language = null, string Dates = "auto", string Design = "modern")
{
    public bool Valid =>
        Theme is "auto" or "light" or "dark" && Language is null or "en" or "de" or "es" or "fr" or "it" or "nl" && Dates is "auto" or "de-DE" or "en-GB" or "en-US"
        && Design is "modern" or "retro";
}

/// <summary>Remembers which capsule was open and, per capsule, who "me" is. The page's display settings are kept here too.</summary>
internal static class Settings
{
    private sealed record File_(string? Capsule, Dictionary<string, string>? Me, Preferences? Preferences = null);

    private static string FileIn(AppPaths paths) => Path.Combine(paths.SettingsDirectory, "settings.json");

    private static File_ Load(AppPaths paths)
    {
        try
        {
            return File.Exists(FileIn(paths))
                ? JsonSerializer.Deserialize<File_>(File.ReadAllText(FileIn(paths)), CapsuleStore.Json) ?? new(null, null)
                : new(null, null);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new(null, null);
        }
    }

    private static void Save(AppPaths paths, File_ file)
    {
        try
        {
            CapsuleStore.CreatePrivateDirectory(paths.SettingsDirectory);
            AtomicFile.Write(FileIn(paths), JsonSerializer.Serialize(file, CapsuleStore.Json));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // convenience only
        }
    }

    /// <summary>The page keeps its settings here: it runs on a new port, so a new origin, at every start.</summary>
    public static Preferences ReadPreferences(AppPaths paths) =>
        Load(paths).Preferences is { } saved && saved with { Design = saved.Design ?? "modern" } is { Valid: true } p ? p : new();

    public static void RememberPreferences(AppPaths paths, Preferences preferences) => Save(paths, Load(paths) with { Preferences = preferences });

    public static string? ReadCapsule(AppPaths paths) => Load(paths).Capsule;

    public static void RememberCapsule(AppPaths paths, string capsule) => Save(paths, Load(paths) with { Capsule = capsule });

    public static string? ReadMe(AppPaths paths, string capsuleId) => Load(paths).Me?.GetValueOrDefault(capsuleId);

    public static void RememberMe(AppPaths paths, string capsuleId, string name)
    {
        var file = Load(paths);
        var me = new Dictionary<string, string>(file.Me ?? []) { [capsuleId] = name };
        Save(paths, file with { Me = me });
    }
}
