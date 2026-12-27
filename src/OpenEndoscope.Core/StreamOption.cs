namespace OpenEndoscope.Core;

/// <summary>One way a camera can deliver a resolution: a USB frame format and the frame rates it offers.</summary>
public sealed record StreamOption(VideoMode Mode, int Type, IReadOnlyList<int> FrameRates)
{
    /// <summary>UVC descriptor types 6 and 7 are Motion-JPEG; 4 and 5 are uncompressed.</summary>
    public static string FormatName(int type) => type is 6 or 7 ? "MJPEG (compressed)" : "YUV (uncompressed)";

    /// <summary>
    /// The option for <paramref name="mode"/> in the preferred format if offered, otherwise the first one,
    /// with the offered frame rate closest to the preferred one (the highest if there is no preference).
    /// </summary>
    public static (StreamOption Option, int Fps)? Choose(
        IEnumerable<StreamOption> options, VideoMode mode, int? preferredType, int? preferredFps)
    {
        var matching = options.Where(o => o.Mode == mode).ToList();
        var option = matching.FirstOrDefault(o => o.Type == preferredType) ?? matching.FirstOrDefault();
        if (option is null) return null;

        var fps = option.FrameRates.Count == 0 ? 0
            : preferredFps is { } wanted ? option.FrameRates.MinBy(f => Math.Abs(f - wanted))
            : option.FrameRates.Max();
        return (option, fps);
    }
}
