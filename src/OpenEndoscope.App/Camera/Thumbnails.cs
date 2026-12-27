using Android.Media;
using OpenEndoscope.Core;

namespace OpenEndoscope.App.Camera;

public static class Thumbnails
{
    /// <summary>A small picture for a capture, or null if none can be made. Video frames are cached.</summary>
    public static ImageSource? For(CaptureFile file)
    {
        if (file.Kind == CaptureKind.Photo) return ImageSource.FromFile(file.Path);

        var cached = Path.Combine(FileSystem.CacheDirectory, file.Name + ".jpg");
        if (!System.IO.File.Exists(cached))
        {
#pragma warning disable CA1422 // The replacement needs Android 10; this works on every supported version.
            using var bitmap = ThumbnailUtils.CreateVideoThumbnail(file.Path, Android.Provider.ThumbnailKind.MiniKind);
#pragma warning restore CA1422
            if (bitmap is null) return null;
            using var stream = System.IO.File.Create(cached);
            bitmap.Compress(Android.Graphics.Bitmap.CompressFormat.Jpeg!, 85, stream);
        }
        return ImageSource.FromFile(cached);
    }
}
