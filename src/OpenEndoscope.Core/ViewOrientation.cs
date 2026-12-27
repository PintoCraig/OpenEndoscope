namespace OpenEndoscope.Core;

/// <summary>How the preview is turned: a clockwise rotation plus optional mirroring.</summary>
public readonly record struct ViewOrientation(int Rotation, bool Mirrored, bool Flipped)
{
    public ViewOrientation RotateClockwise() => this with { Rotation = (Rotation + 90) % 360 };

    public ViewOrientation ToggleMirror() => this with { Mirrored = !Mirrored };

    public ViewOrientation ToggleFlip() => this with { Flipped = !Flipped };

    /// <summary>Bit 0 = mirrored horizontally, bit 1 = flipped vertically.</summary>
    public int MirrorBits => (Mirrored ? 1 : 0) | (Flipped ? 2 : 0);

    /// <summary>The picture's width and height once rotated.</summary>
    public VideoMode Apply(VideoMode mode) => Rotation % 180 == 0 ? mode : new VideoMode(mode.Height, mode.Width);
}
