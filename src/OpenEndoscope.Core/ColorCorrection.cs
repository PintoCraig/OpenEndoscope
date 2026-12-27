namespace OpenEndoscope.Core;

/// <summary>
/// White balance gains, a black level, and a brightening curve. The same maths runs in the preview
/// shader and, through <see cref="Apply"/>, on saved photos. Channel values are 0 to 1.
/// </summary>
/// <param name="Lift">1 leaves brightness alone; higher values raise dark and middle tones.</param>
public readonly record struct ColorCorrection(float Red, float Green, float Blue, float Black, float Lift)
{
    /// <summary>White balance fades out between this brightness and full white.</summary>
    public const float HighlightStart = 0.7f;

    private const float TargetMiddle = 0.42f;
    private const float MaxLift = 4f;

    public static ColorCorrection None => new(1, 1, 1, 0, 1);

    /// <summary>Moves part of the way towards <paramref name="target"/>, so the picture doesn't flicker.</summary>
    public ColorCorrection Towards(ColorCorrection target, float amount) => new(
        Red + (target.Red - Red) * amount,
        Green + (target.Green - Green) * amount,
        Blue + (target.Blue - Blue) * amount,
        Black + (target.Black - Black) * amount,
        Lift + (target.Lift - Lift) * amount);

    /// <summary>Corrects one ARGB pixel.</summary>
    public int Apply(int argb)
    {
        float r = ((argb >> 16) & 0xFF) / 255f, g = ((argb >> 8) & 0xFF) / 255f, b = (argb & 0xFF) / 255f;

        // Already blown-out areas keep their colour; balancing them would tint white the opposite way.
        var fade = Math.Clamp((Math.Max(r, Math.Max(g, b)) - HighlightStart) / (1 - HighlightStart), 0, 1);
        r *= Red + (1 - Red) * fade;
        g *= Green + (1 - Green) * fade;
        b *= Blue + (1 - Blue) * fade;

        r = Math.Clamp((r - Black) / (1 - Black), 0, 1);
        g = Math.Clamp((g - Black) / (1 - Black), 0, 1);
        b = Math.Clamp((b - Black) / (1 - Black), 0, 1);

        // The curve maps 0 to 0 and 1 to 1, so it brightens without clipping. Scaling all channels
        // by the same factor, limited by the largest, keeps the hue.
        var luma = 0.299f * r + 0.587f * g + 0.114f * b;
        var scale = Lift / (1 + (Lift - 1) * luma);
        var largest = Math.Max(r, Math.Max(g, b));
        if (largest * scale > 1) scale = 1 / largest;

        return (argb & unchecked((int)0xFF000000)) | (Byte(r * scale) << 16) | (Byte(g * scale) << 8) | Byte(b * scale);
    }

    /// <summary>Works out a correction from a sample of ARGB pixels.</summary>
    public static ColorCorrection Analyze(ReadOnlySpan<int> pixels)
    {
        // White balance assumes the scene averages out to grey. Blown-out and black pixels say nothing about colour.
        long r = 0, g = 0, b = 0, counted = 0;
        foreach (var p in pixels)
        {
            var (pr, pg, pb) = ((p >> 16) & 0xFF, (p >> 8) & 0xFF, p & 0xFF);
            var max = Math.Max(pr, Math.Max(pg, pb));
            if (max is >= 240 or <= 8) continue;
            r += pr;
            g += pg;
            b += pb;
            counted++;
        }

        var (red, green, blue) = (1f, 1f, 1f);
        if (counted > pixels.Length / 20 && r > 0 && g > 0 && b > 0)
        {
            var grey = (r + g + b) / 3f;
            red = Balance(grey / r);
            green = Balance(grey / g);
            blue = Balance(grey / b);
        }

        var histogram = new int[256];
        foreach (var p in pixels)
        {
            var luma = 0.299f * red * ((p >> 16) & 0xFF) + 0.587f * green * ((p >> 8) & 0xFF) + 0.114f * blue * (p & 0xFF);
            histogram[Math.Clamp((int)luma, 0, 255)]++;
        }

        var black = Math.Min(Percentile(histogram, pixels.Length, 0.01) / 255f, 0.06f);
        var middle = Math.Clamp((Percentile(histogram, pixels.Length, 0.50) / 255f - black) / (1 - black), 0.01f, 0.99f);
        // The lift that moves the middle tone to the target.
        var lift = TargetMiddle * (1 - middle) / (middle * (1 - TargetMiddle));

        return new(red, green, blue, black, Math.Clamp(lift, 1, MaxLift));
    }

    private static int Byte(float value) => (int)Math.Clamp(value * 255 + 0.5f, 0, 255);

    // Corrects part of a colour cast, within limits, so a strongly coloured object doesn't turn grey.
    private static float Balance(float gain) => Math.Clamp(1 + (gain - 1) * 0.6f, 0.75f, 1.5f);

    private static int Percentile(int[] histogram, int total, double fraction)
    {
        var wanted = total * fraction;
        var seen = 0;
        for (var value = 0; value < histogram.Length; value++)
        {
            seen += histogram[value];
            if (seen >= wanted) return value;
        }
        return 255;
    }
}
