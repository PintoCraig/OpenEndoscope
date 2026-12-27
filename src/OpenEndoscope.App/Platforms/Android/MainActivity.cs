using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace OpenEndoscope.App;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density |
                           ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden)]
public class MainActivity : MauiAppCompatActivity
{
    public static bool IsRunning { get; private set; }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        IsRunning = true;
    }

    protected override void OnResume()
    {
        base.OnResume();
        Camera.FloatingWindow.Hide();
    }

    protected override void OnDestroy()
    {
        IsRunning = false;
        base.OnDestroy();
    }
}
