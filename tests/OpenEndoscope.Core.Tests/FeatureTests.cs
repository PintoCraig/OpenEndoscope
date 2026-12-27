using OpenEndoscope.Core;
using Xunit;

namespace OpenEndoscope.Core.Tests;

public class FeatureTests
{
    private static readonly VideoMode Vga = new(640, 480);

    [Fact]
    public void Stream_choice_honours_preferences_and_falls_back()
    {
        StreamOption[] options = [new(Vga, 5, [15, 10]), new(Vga, 7, [30, 20, 10])];

        var preferred = StreamOption.Choose(options, Vga, 7, 22);
        Assert.Equal((7, 20), (preferred!.Value.Option.Type, preferred.Value.Fps));

        var fallback = StreamOption.Choose(options, Vga, null, null);
        Assert.Equal((5, 15), (fallback!.Value.Option.Type, fallback.Value.Fps));

        Assert.Null(StreamOption.Choose(options, new VideoMode(1, 1), null, null));
    }

    [Theory]
    [InlineData(0, -1, 0)]
    [InlineData(1, 0, 90)]
    [InlineData(0, 1, 180)]
    [InlineData(-1, 0, -90)]
    public void Angle_is_clockwise_from_the_top(double dx, double dy, double expected) =>
        Assert.Equal(expected, Angles.FromOffset(dx, dy), 6);

    [Theory]
    [InlineData(270, -90)]
    [InlineData(-180, 180)]
    [InlineData(720, 0)]
    public void Angles_wrap(double input, double expected) => Assert.Equal(expected, Angles.Normalize(input), 6);

    [Fact]
    public void Captures_are_grouped_by_day_newest_first()
    {
        var now = new DateTime(2025, 3, 10, 12, 0, 0);
        CaptureFile File(string name, DateTime taken) => new(name, CaptureKind.Photo, taken);

        var groups = CaptureGroups.ByDay(
            [File("old", now.AddDays(-9)), File("y", now.AddDays(-1)), File("a", now.AddHours(-2)), File("b", now)], now);

        Assert.Equal(["Today", "Yesterday", "1 March 2025"], groups.Select(g => g.Title));
        Assert.Equal(["b", "a"], groups[0].Files.Select(f => f.Path));
    }
}
