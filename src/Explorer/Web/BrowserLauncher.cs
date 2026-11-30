using System.Diagnostics;

namespace FacebookArchive.Web;

public static class BrowserLauncher
{
    /// <summary>A page, readable only by this user, that forwards to the link.</summary>
    public sealed class Redirect : IDisposable
    {
        private readonly string _directory;

        internal Redirect(string url)
        {
            _directory = Directory.CreateTempSubdirectory("fae-open-").FullName; // owner-only on Unix
            Path = System.IO.Path.Combine(_directory, "open.html");
            File.WriteAllText(Path, $"<!doctype html><meta charset=utf-8><meta http-equiv=\"refresh\" content=\"0;url={url}\">");
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_directory, recursive: true);
            }
            catch (IOException)
            {
                // the system clears its temporary folder
            }
        }
    }

    public static Redirect WriteRedirect(string url) => new(url);

    public static bool TryOpen(string url)
    {
        try
        {
            var start = OperatingSystem.IsWindows()
                ? new ProcessStartInfo("cmd", ["/c", "start", "", url]) { CreateNoWindow = true }
                : new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open", [url]);
            start.UseShellExecute = false;
            using var process = Process.Start(start);
            return process is not null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
