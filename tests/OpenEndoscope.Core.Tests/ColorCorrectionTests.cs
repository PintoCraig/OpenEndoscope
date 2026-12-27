using OpenEndoscope.Core;
using Xunit;

namespace OpenEndoscope.Core.Tests;

public class ColorCorrectionTests
{
    private static int Rgb(int r, int g, int b) => unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;

    private static int[] Ramp(int from, int to, double r = 1, double g = 1, double b = 1) => Enumerable.Range(0, 1000)
        .Select(i => from + (to - from) * i / 999)
        .Select(v => Rgb((int)(v * r), (int)(v * g), (int)(v * b)))
        .ToArray();

    // A flat 5x5 picture, so noise reduction has nothing to do.
    private static int Correct(ColorCorrection correction, int color) =>
        correction.Apply(Enumerable.Repeat(color, 25).ToArray(), 5, 5)[12];

    private static int Green(int argb) => (argb >> 8) & 0xFF;

    [Fact]
    public void A_dark_picture_is_brightened_without_clipping_highlights()
    {
        var correction = ColorCorrection.Analyze(Ramp(0, 80));
        Assert.True(Green(Correct(correction, Rgb(40, 40, 40))) > 80);
        Assert.InRange(Green(Correct(correction, Rgb(200, 200, 200))), 200, 250);
    }

    [Fact]
    public void A_warm_cast_is_reduced()
    {
        var correction = ColorCorrection.Analyze(Ramp(20, 200, r: 1.2, g: 0.8, b: 0.6));
        Assert.True(correction.Blue > correction.Green && correction.Green > correction.Red);
    }

    [Fact]
    public void Blown_out_white_stays_white() => Assert.Equal(
        Rgb(255, 255, 255), Correct(new(0.75f, 1.1f, 1.5f, 0.05f, 0, 0, 3), Rgb(255, 255, 255)));

    [Fact]
    public void A_bright_grey_picture_is_left_alone()
    {
        var correction = ColorCorrection.Analyze(Ramp(0, 252));
        Assert.Equal(1, correction.Lift);
        Assert.InRange(Green(Correct(correction, Rgb(128, 128, 128))), 122, 134);
    }

    [Fact]
    public void No_correction_leaves_middle_tones_alone() =>
        Assert.Equal(Rgb(60, 130, 180), Correct(ColorCorrection.None, Rgb(60, 130, 180)));

    [Fact]
    public void Lift_is_limited_on_a_black_picture() =>
        Assert.Equal(4, ColorCorrection.Analyze(Ramp(0, 0)).Lift);

    [Fact]
    public void Smoothing_moves_part_of_the_way() =>
        Assert.Equal(1.5f, ColorCorrection.None.Towards(new(2, 2, 2, 0, 0, 0, 3), 0.5f).Red);

    [Fact]
    public void Bright_areas_with_a_warm_cast_turn_grey_not_orange()
    {
        var result = Correct(ColorCorrection.Analyze(Ramp(20, 200, r: 1.2, g: 0.8, b: 0.6)), Rgb(255, 215, 180));
        Assert.InRange(((result >> 16) & 0xFF) - (result & 0xFF), -3, 3);
        Assert.InRange(Green(result), 200, 250);
    }

    [Fact]
    public void A_tint_in_the_blacks_is_removed()
    {
        var tinted = ColorCorrection.Analyze(Enumerable.Range(0, 1000).Select(i => Rgb(12 + i / 6, i / 6, i / 6)).ToArray());
        Assert.True(tinted.BlackRed > 0.04f && tinted.BlackBlue < 0.02f);
    }

    [Fact]
    public void Noise_is_smoothed_but_edges_stay()
    {
        // Left half dark with alternating noise, right half bright.
        var picture = Enumerable.Range(0, 400)
            .Select(i => i % 20 >= 10 ? Rgb(150, 150, 150) : (i / 40 + i % 20 / 2) % 2 == 0 ? Rgb(26, 20, 20) : Rgb(20, 20, 26))
            .ToArray();
        var result = ColorCorrection.None.Apply(picture, 20, 20);

        static int Tint(int p) => ((p >> 16) & 0xFF) - (p & 0xFF);
        Assert.True(Math.Abs(Tint(result[204]) - Tint(result[206])) < 6);
        Assert.InRange(Green(result[209]), 15, 30);
        Assert.InRange(Green(result[210]), 145, 155);
    }
}
