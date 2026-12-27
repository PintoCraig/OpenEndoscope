namespace OpenEndoscope.Core;

/// <summary>A preview resolution offered by a camera.</summary>
public readonly record struct VideoMode(int Width, int Height)
{
    public override string ToString() => $"{Width} x {Height}";

    /// <summary>Removes duplicates (cameras list a size once per pixel format) and sorts largest first.</summary>
    public static IReadOnlyList<VideoMode> Normalize(IEnumerable<VideoMode> modes) => modes
        .Where(m => m.Width > 0 && m.Height > 0)
        .Distinct()
        .OrderByDescending(m => (long)m.Width * m.Height)
        .ThenByDescending(m => m.Width)
        .ToList();

    /// <summary>
    /// The saved mode if the camera still offers it, otherwise the largest mode up to 720p
    /// (old phones struggle above that), otherwise the smallest available.
    /// </summary>
    public static VideoMode? Choose(IEnumerable<VideoMode> modes, VideoMode? saved)
    {
        var list = Normalize(modes);
        if (list.Count == 0) return null;
        if (saved is { } s && list.Contains(s)) return s;

        foreach (var mode in list)
        {
            if ((long)mode.Width * mode.Height <= 1280L * 720) return mode;
        }
        return list[^1];
    }
}
