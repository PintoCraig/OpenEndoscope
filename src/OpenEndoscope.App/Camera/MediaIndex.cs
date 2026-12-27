using Android.Media;

namespace OpenEndoscope.App.Camera;

public static class MediaIndex
{
    /// <summary>Where captures are kept. Visible to the phone's gallery and over USB.</summary>
    public static string Folder => Path.Combine(
        Android.OS.Environment.GetExternalStoragePublicDirectory(Android.OS.Environment.DirectoryDcim)!.AbsolutePath,
        "OpenEndoscope");

    /// <summary>Tells the phone about a new or deleted file so its gallery stays current.</summary>
    public static void Add(string path) =>
        MediaScannerConnection.ScanFile(Android.App.Application.Context, [path], null, (MediaScannerConnection.IOnScanCompletedListener?)null);
}
