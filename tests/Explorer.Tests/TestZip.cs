using System.IO.Compression;
using System.Text;

namespace FacebookArchive.Tests;

internal static class TestZip
{
    public static string Create(string path, params (string Name, string Text)[] entries)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, text) in entries)
        {
            using var stream = zip.CreateEntry(name).Open();
            stream.Write(Encoding.UTF8.GetBytes(text));
        }
        return path;
    }
}

internal static class Disk
{
    /// <summary>Tests must not depend on how full this machine's disk happens to be.</summary>
    public static long Plenty(string folder) => long.MaxValue;
}

internal sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("fae-").FullName;

    public string this[string relative] => System.IO.Path.Combine(Path, relative);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
