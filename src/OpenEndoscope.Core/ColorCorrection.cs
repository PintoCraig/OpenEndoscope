namespace OpenEndoscope.Core;

/// <summary>
/// White balance gains, a black level per channel, and a brightening curve, applied after light noise
/// reduction. The same maths runs in the preview shader and, through <see cref="Apply"/>, on saved
/// photos. Channel values are 0 to 1.
/// </summary>
/// <param name="Lift">1 leaves brightness alone; higher values raise dark and middle tones.</param>
public readonly record struct ColorCorrection(
    float Red, float Green, float Blue, float BlackRed, float BlackGreen, float BlackBlue, float Lift)
{
    private const float TargetMiddle = 0.42f;
    private const float MaxLift = 4f;
    private const float MaxBlack = 0.06f;

    /// <summary>The starting point for <see cref="Towards"/>.</summary>
    public static ColorCorrection None => new(1, 1, 1, 0, 0, 0, 1);

    /// <summary>Moves part of the way towards <paramref name="target"/>, so the picture doesn't flicker.</summary>
    public ColorCorrection Towards(ColorCorrection target, float amount) => new(
        Red + (target.Red - Red) * amount,
        Green + (target.Green - Green) * amount,
        Blue + (target.Blue - Blue) * amount,
        BlackRed + (target.BlackRed - BlackRed) * amount,
        BlackGreen + (target.BlackGreen - BlackGreen) * amount,
        BlackBlue + (target.BlackBlue - BlackBlue) * amount,
        Lift + (target.Lift - Lift) * amount);

    /// <summary>Corrects a whole ARGB picture. Keep in step with the shader in EnhanceRenderer.</summary>
    public int[] Apply(int[] pixels, int width, int height)
    {
        var result = new int[pixels.Length];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (r, g, b) = Denoise(pixels, width, height, x, y);
                result[y * width + x] = Correct(r, g, b);
            }
        }
        return result;
    }

    /// <summary>
    /// Averages with neighbours of similar brightness, which keeps edges. Brightness detail is mostly
    /// put back, except in the dark; colour noise is not.
    /// </summary>
    private static (float R, float G, float B) Denoise(int[] pixels, int width, int height, int x, int y)
    {
        var (r, g, b) = Channels(pixels[y * width + x]);
        var luma = Luma(r, g, b);
        float sumR = 0, sumG = 0, sumB = 0, sum = 0;
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var (nr, ng, nb) = Channels(pixels[
                    Math.Clamp(y + dy * 2, 0, height - 1) * width + Math.Clamp(x + dx * 2, 0, width - 1)]);
                var difference = (Luma(nr, ng, nb) - luma) / 0.045f;
                var weight = MathF.Exp(-difference * difference);
                sumR += nr * weight;
                sumG += ng * weight;
                sumB += nb * weight;
                sum += weight;
            }
        }

        (sumR, sumG, sumB) = (sumR / sum, sumG / sum, sumB / sum);
        var detail = (luma - Luma(sumR, sumG, sumB)) * Math.Clamp(0.35f + luma * 1.5f, 0, 1);
        return (sumR + detail, sumG + detail, sumB + detail);
    }

    private int Correct(float r, float g, float b)
    {
        var grey = Luma(r, g, b);
        // Nearly blown-out areas have lost their real colour, so they fade to grey of the same brightness.
        var fade = SmoothStep(0.8f, 1, Math.Max(r, Math.Max(g, b)));
        r = Mix(Math.Max(0, (r - BlackRed) / (1 - BlackRed)) * Red, grey, fade);
        g = Mix(Math.Max(0, (g - BlackGreen) / (1 - BlackGreen)) * Green, grey, fade);
        b = Mix(Math.Max(0, (b - BlackBlue) / (1 - BlackBlue)) * Blue, grey, fade);

        // The curve maps 0 to 0 and 1 to 1, so it brightens without clipping.
        var luma = Math.Clamp(Luma(r, g, b), 0, 1);
        var bright = luma * Lift / (1 + (Lift - 1) * luma);
        var scale = Lift / (1 + (Lift - 1) * luma);

        // Colour in deep shadows is mostly noise, so it comes in gradually.
        scale *= Math.Clamp(0.35f + luma * 8, 0, 1);
        r = (r - luma) * scale;
        g = (g - luma) * scale;
        b = (b - luma) * scale;

        // A colour too bright to show loses saturation rather than brightness.
        var largest = Math.Max(r, Math.Max(g, b));
        var fit = largest > 1 - bright ? (1 - bright) / Math.Max(largest, 0.0001f) : 1;
        return unchecked((int)0xFF000000) | (Byte(bright + r * fit) << 16) | (Byte(bright + g * fit) << 8) | Byte(bright + b * fit);
    }

    /// <summary>Works out a correction from a sample of ARGB pixels.</summary>
    public static ColorCorrection Analyze(ReadOnlySpan<int> pixels)
    {
        var (reds, greens, blues) = (new int[256], new int[256], new int[256]);
        foreach (var p in pixels)
        {
            reds[(p >> 16) & 0xFF]++;
            greens[(p >> 8) & 0xFF]++;
            blues[p & 0xFF]++;
        }
        var blackRed = Black(reds, pixels.Length);
        var blackGreen = Black(greens, pixels.Length);
        var blackBlue = Black(blues, pixels.Length);

        // White balance assumes the scene averages out to grey. The fourth power makes bright surfaces
        // count most. Blown-out and black pixels say nothing about colour.
        double sumR = 0, sumG = 0, sumB = 0;
        var counted = 0;
        foreach (var p in pixels)
        {
            var (r, g, b) = Channels(p);
            if (Math.Max(r, Math.Max(g, b)) is > 0.94f or < 0.06f) continue;
            sumR += Math.Pow(Math.Max(0, r - blackRed), 4);
            sumG += Math.Pow(Math.Max(0, g - blackGreen), 4);
            sumB += Math.Pow(Math.Max(0, b - blackBlue), 4);
            counted++;
        }

        var (red, green, blue) = (1f, 1f, 1f);
        if (counted > pixels.Length / 20 && sumR > 0 && sumG > 0 && sumB > 0)
        {
            var (r, g, b) = (Math.Pow(sumR, 0.25), Math.Pow(sumG, 0.25), Math.Pow(sumB, 0.25));
            var grey = (r + g + b) / 3;
            (red, green, blue) = (Balance(grey / r), Balance(grey / g), Balance(grey / b));
        }

        var lumas = new int[256];
        foreach (var p in pixels)
        {
            var (r, g, b) = Channels(p);
            lumas[Byte(Luma(
                Math.Max(0, r - blackRed) / (1 - blackRed) * red,
                Math.Max(0, g - blackGreen) / (1 - blackGreen) * green,
                Math.Max(0, b - blackBlue) / (1 - blackBlue) * blue))]++;
        }
        var middle = Math.Clamp(Percentile(lumas, pixels.Length, 0.50) / 255f, 0.01f, 0.99f);
        // The lift that moves the middle tone to the target.
        var lift = TargetMiddle * (1 - middle) / (middle * (1 - TargetMiddle));

        return new(red, green, blue, blackRed, blackGreen, blackBlue, Math.Clamp(lift, 1, MaxLift));
    }

    private static (float R, float G, float B) Channels(int argb) =>
        (((argb >> 16) & 0xFF) / 255f, ((argb >> 8) & 0xFF) / 255f, (argb & 0xFF) / 255f);

    private static float Luma(float r, float g, float b) => 0.299f * r + 0.587f * g + 0.114f * b;

    private static float Mix(float from, float to, float amount) => from + (to - from) * amount;

    private static float SmoothStep(float from, float to, float value)
    {
        var t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static int Byte(float value) => (int)Math.Clamp(value * 255 + 0.5f, 0, 255);

    // Corrects most of a colour cast, within limits, so a strongly coloured scene doesn't turn fully grey.
    private static float Balance(double gain) => (float)Math.Clamp(1 + (gain - 1) * 0.85, 0.6, 1.9);

    // Per channel, because cheap sensors tint their blacks. Limited, so dark pictures keep their shadows.
    private static float Black(int[] histogram, int total) =>
        Math.Min(Percentile(histogram, total, 0.01) / 255f, MaxBlack);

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
