using OpenEndoscope.Core;
using Xunit;

namespace OpenEndoscope.Core.Tests;

public class CoreTests
{
    private static readonly VideoMode Vga = new(640, 480);
    private static readonly VideoMode Hd = new(1280, 720);
    private static readonly VideoMode FullHd = new(1920, 1080);

    [Fact]
    public void Normalize_removes_duplicates_and_sorts_largest_first() =>
        Assert.Equal([FullHd, Hd, Vga], VideoMode.Normalize([Vga, FullHd, Hd, Vga, new(0, 0)]));

    [Fact]
    public void Choose_prefers_saved_then_720p_then_smallest()
    {
        Assert.Equal(FullHd, VideoMode.Choose([Vga, Hd, FullHd], FullHd));
        Assert.Equal(Hd, VideoMode.Choose([Vga, Hd, FullHd], new VideoMode(800, 600)));
        Assert.Equal(FullHd, VideoMode.Choose([FullHd], null));
        Assert.Null(VideoMode.Choose([], null));
    }

    [Fact]
    public void Rotation_wraps_and_swaps_width_and_height()
    {
        var turned = default(ViewOrientation).RotateClockwise();
        Assert.Equal(new VideoMode(720, 1280), turned.Apply(Hd));
        Assert.Equal(0, turned.RotateClockwise().RotateClockwise().RotateClockwise().Rotation);
    }

    [Fact]
    public void Mirror_and_flip_combine_into_bits() =>
        Assert.Equal(3, default(ViewOrientation).ToggleMirror().ToggleFlip().MirrorBits);

    [Fact]
    public void Captures_are_named_listed_and_never_overwritten()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var now = new DateTime(2025, 3, 4, 5, 6, 7);
            var first = CaptureFiles.NewPath(folder, CaptureKind.Photo, now);
            File.WriteAllText(first, "");
            var second = CaptureFiles.NewPath(folder, CaptureKind.Photo, now);
            File.WriteAllText(second, "");
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "");

            Assert.Equal("IMG_20250304_050607.jpg", Path.GetFileName(first));
            Assert.Equal("IMG_20250304_050607_2.jpg", Path.GetFileName(second));
            Assert.Equal(2, CaptureFiles.List(folder).Count);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(65, "01:05")]
    [InlineData(3661, "1:01:01")]
    public void Durations_are_formatted(int seconds, string expected) =>
        Assert.Equal(expected, CaptureFiles.FormatDuration(TimeSpan.FromSeconds(seconds)));
}
