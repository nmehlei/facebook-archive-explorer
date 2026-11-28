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

/// <summary>Remembers which capsule was open and, per capsule, who "me" is. Nothing else is stored outside the capsule.</summary>
internal static class Settings
{
    private sealed record File_(string? Capsule, Dictionary<string, string>? Me);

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
