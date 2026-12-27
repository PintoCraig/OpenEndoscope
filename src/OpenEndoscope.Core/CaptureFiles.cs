using System.Globalization;

namespace OpenEndoscope.Core;

public enum CaptureKind { Photo, Video }

public sealed record CaptureFile(string Path, CaptureKind Kind, DateTime Modified)
{
    public string Name => System.IO.Path.GetFileName(Path);
}

/// <summary>Naming and listing of saved photos and videos.</summary>
public static class CaptureFiles
{
    /// <summary>A timestamped path in <paramref name="folder"/> that doesn't overwrite an existing file.</summary>
    public static string NewPath(string folder, CaptureKind kind, DateTime now)
    {
        var (prefix, extension) = kind == CaptureKind.Photo ? ("IMG", ".jpg") : ("VID", ".mp4");
        var stem = $"{prefix}_{now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}";

        var path = Path.Combine(folder, stem + extension);
        for (var i = 2; File.Exists(path); i++)
        {
            path = Path.Combine(folder, $"{stem}_{i}{extension}");
        }
        return path;
    }

    public static CaptureKind? KindOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => CaptureKind.Photo,
        ".mp4" => CaptureKind.Video,
        _ => null,
    };

    /// <summary>Saved captures, newest first. Empty if the folder doesn't exist yet.</summary>
    public static IReadOnlyList<CaptureFile> List(string folder)
    {
        if (!Directory.Exists(folder)) return [];

        return new DirectoryInfo(folder).EnumerateFiles()
            .Select(f => KindOf(f.Name) is { } kind ? new CaptureFile(f.FullName, kind, f.LastWriteTime) : null)
            .OfType<CaptureFile>()
            .OrderByDescending(f => f.Modified)
            .ThenByDescending(f => f.Name, StringComparer.Ordinal)
            .ToList();
    }

    public static string FormatDuration(TimeSpan elapsed) => elapsed.TotalHours >= 1
        ? elapsed.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
        : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
}
