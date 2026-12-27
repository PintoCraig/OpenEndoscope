using Android.Graphics;

namespace OpenEndoscope.App.Camera;

public static class Photos
{
    /// <summary>Rewrites a JPEG turned clockwise; the canvas grows and the new corners are black.</summary>
    public static void Rotate(string path, double degrees)
    {
        using var source = BitmapFactory.DecodeFile(path);
        if (source is null) return;

        using var matrix = new Matrix();
        matrix.PostRotate((float)degrees);
        using var turned = Bitmap.CreateBitmap(source, 0, 0, source.Width, source.Height, matrix, true)!;
        using var stream = System.IO.File.Create(path);
        turned.Compress(Bitmap.CompressFormat.Jpeg!, 95, stream);
    }
}
