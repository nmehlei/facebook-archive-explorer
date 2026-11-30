namespace FacebookArchive.Index;

/// <summary>Where the index of a capsule lives: the user's cache folder, never inside the capsule.</summary>
public static class CachePaths
{
    public const string AppFolder = "facebook-archive-explorer";

    public static string BaseDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolder);
        }
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(home, "Library", "Caches", AppFolder);
        }
        var xdg = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
        return Path.Combine(string.IsNullOrEmpty(xdg) ? Path.Combine(home, ".cache") : xdg, AppFolder);
    }

    /// <summary>Named by the capsule's id, so the file name says nothing about where the capsule is.</summary>
    public static string ForCapsule(string capsuleId, string? baseDirectory = null) =>
        Path.Combine(baseDirectory ?? BaseDirectory(), $"{capsuleId}.sqlite");

    public static void EnsurePrivateDirectory(string directory)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(directory);
        }
        else
        {
            const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
            Directory.CreateDirectory(directory, Private);
            File.SetUnixFileMode(directory, Private); // also when the folder was there before, with wider rights
        }
    }
}
