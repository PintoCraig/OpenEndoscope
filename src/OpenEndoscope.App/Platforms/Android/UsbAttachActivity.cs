using Android.App;
using Android.Content;
using Android.Hardware.Usb;
using Android.OS;

namespace OpenEndoscope.App;

/// <summary>
/// Receives "camera plugged in" from Android, which lets the app open by itself. It is separate from
/// <see cref="MainActivity"/> because a camera can reconnect at any moment, and that must not pull the
/// app in front of a viewer or share sheet the user has open.
/// </summary>
[Activity(
    Name = "io.github.openendoscope.UsbAttachActivity",
    Theme = "@android:style/Theme.NoDisplay",
    Exported = true,
    TaskAffinity = "",
    ExcludeFromRecents = true,
    NoHistory = true)]
[IntentFilter([UsbManager.ActionUsbDeviceAttached])]
[MetaData(UsbManager.ActionUsbDeviceAttached, Resource = "@xml/usb_video_devices")]
public class UsbAttachActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // A running app already hears about the camera from the library.
        if (!MainActivity.IsRunning)
        {
            StartActivity(new Intent(this, typeof(MainActivity)).AddFlags(ActivityFlags.NewTask));
        }
        Finish();
    }
}
