using Android.Graphics;
using OpenEndoscope.Core;

namespace OpenEndoscope.App.Camera;

public static class Photos
{
    /// <summary>
    /// Rewrites a JPEG with the colour correction applied and turned clockwise; when turned, the
    /// canvas grows and the new corners are black.
    /// </summary>
    public static void Adjust(string path, ColorCorrection? correction, double degrees)
    {
        if (correction is null && degrees == 0) return;

        using var source = BitmapFactory.DecodeFile(path);
        if (source is null) return;

        var (width, height) = (source.Width, source.Height);
        var pixels = new int[width * height];
        source.GetPixels(pixels, 0, width, 0, 0, width, height);
        if (correction is { } c)
        {
            for (var i = 0; i < pixels.Length; i++) pixels[i] = c.Apply(pixels[i]);
        }
        using var corrected = Bitmap.CreateBitmap(pixels, width, height, Bitmap.Config.Argb8888!)!;

        using var matrix = new Matrix();
        matrix.PostRotate((float)degrees);
        using var turned = Bitmap.CreateBitmap(corrected, 0, 0, corrected.Width, corrected.Height, matrix, true)!;
        using var stream = System.IO.File.Create(path);
        turned.Compress(Bitmap.CompressFormat.Jpeg!, 95, stream);
    }
}
