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

    private static int Green(int argb) => (argb >> 8) & 0xFF;

    [Fact]
    public void A_dark_picture_is_brightened_without_clipping_highlights()
    {
        var correction = ColorCorrection.Analyze(Ramp(0, 80));
        Assert.True(Green(correction.Apply(Rgb(40, 40, 40))) > 80);
        Assert.InRange(Green(correction.Apply(Rgb(200, 200, 200))), 200, 250);
    }

    [Fact]
    public void A_warm_cast_is_reduced()
    {
        var correction = ColorCorrection.Analyze(Ramp(20, 200, r: 1.2, g: 0.8, b: 0.6));
        Assert.True(correction.Blue > correction.Green && correction.Green > correction.Red);
    }

    [Fact]
    public void Blown_out_white_stays_white() => Assert.Equal(
        Rgb(255, 255, 255), new ColorCorrection(0.75f, 1.1f, 1.5f, 0.05f, 3).Apply(Rgb(255, 255, 255)));

    [Fact]
    public void A_bright_grey_picture_is_left_alone()
    {
        var correction = ColorCorrection.Analyze(Ramp(0, 252));
        Assert.Equal(1, correction.Lift);
        Assert.InRange(Green(correction.Apply(Rgb(128, 128, 128))), 122, 134);
    }

    [Fact]
    public void No_correction_changes_nothing() =>
        Assert.Equal(Rgb(12, 130, 250), ColorCorrection.None.Apply(Rgb(12, 130, 250)));

    [Fact]
    public void Lift_is_limited_on_a_black_picture() =>
        Assert.Equal(4, ColorCorrection.Analyze(Ramp(0, 0)).Lift);

    [Fact]
    public void Smoothing_moves_part_of_the_way() =>
        Assert.Equal(1.5f, ColorCorrection.None.Towards(new(2, 2, 2, 0, 3), 0.5f).Red);
}
