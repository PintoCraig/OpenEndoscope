namespace OpenEndoscope.Core;

public static class Angles
{
    /// <summary>Wraps degrees into the range -180 (exclusive) to 180 (inclusive).</summary>
    public static double Normalize(double degrees)
    {
        var wrapped = degrees % 360;
        if (wrapped > 180) wrapped -= 360;
        if (wrapped <= -180) wrapped += 360;
        return wrapped;
    }

    /// <summary>
    /// The clockwise angle from straight up to a point, given its offset from the centre in screen
    /// coordinates (y grows downwards).
    /// </summary>
    public static double FromOffset(double dx, double dy) => Normalize(Math.Atan2(dx, -dy) * 180 / Math.PI);
}
