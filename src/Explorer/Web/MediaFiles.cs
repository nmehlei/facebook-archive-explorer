using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;

namespace FacebookArchive.Web;

/// <summary>
/// Serves files from the capsule's media folder only. Paths must stay relative and are resolved through every
/// symbolic link before the containment check. Only passive media types are shown inline; everything else
/// (HTML, SVG, PDF, …) is a download, so it can never run script on our origin.
/// </summary>
public sealed class MediaFiles(string capsuleRoot)
{
    private static readonly FileExtensionContentTypeProvider Types = CreateTypes();
    private readonly string _root = RealPath(Path.Combine(Path.GetFullPath(capsuleRoot), "media"));

    public IResult Serve(string? relativePath)
    {
        var file = Resolve(relativePath);
        if (file is null)
        {
            return Results.NotFound();
        }
        var type = Types.TryGetContentType(file, out var t) ? t : "application/octet-stream";
        return IsInline(type)
            ? Results.File(file, type, enableRangeProcessing: true)
            : Results.File(file, "application/octet-stream", fileDownloadName: Path.GetFileName(file), enableRangeProcessing: true);
    }

    /// <summary>The real path of a file inside the media folder, or null.</summary>
    internal string? Resolve(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath))
        {
            return null;
        }
        var decoded = relativePath.Replace('\\', '/');
        if (decoded.StartsWith('/') || decoded.Contains(':', StringComparison.Ordinal) || decoded.Contains('\0', StringComparison.Ordinal))
        {
            return null;
        }
        var segments = decoded.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(s => s is "." or ".."))
        {
            return null;
        }
        try
        {
            var real = RealPath(Path.Combine([_root, .. segments]));
            var inside = real.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal);
            return inside && File.Exists(real) ? real : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static bool IsInline(string type) =>
        type is "image/jpeg" or "image/png" or "image/gif" or "image/webp" or "image/bmp"
        || type.StartsWith("video/", StringComparison.Ordinal)
        || type.StartsWith("audio/", StringComparison.Ordinal);

    /// <summary>Resolves symlinks component by component (also directory links in the middle of the path).</summary>
    internal static string RealPath(string path, int depth = 0)
    {
        if (depth > 32)
        {
            throw new IOException("too many symbolic links");
        }
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full)!;
        var current = root;
        foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var next = Path.Combine(current, part);
            var info = new FileInfo(next);
            if (info.LinkTarget is not null)
            {
                var target = info.LinkTarget;
                next = RealPath(Path.IsPathRooted(target) ? target : Path.Combine(current, target), depth + 1);
            }
            current = next;
        }
        return current;
    }

    private static FileExtensionContentTypeProvider CreateTypes()
    {
        var provider = new FileExtensionContentTypeProvider();
        provider.Mappings[".opus"] = "audio/ogg";
        provider.Mappings[".m4a"] = "audio/mp4";
        provider.Mappings[".aac"] = "audio/aac";
        provider.Mappings[".amr"] = "audio/amr";
        provider.Mappings[".3gp"] = "video/3gpp";
        provider.Mappings[".webp"] = "image/webp";
        return provider;
    }
}
