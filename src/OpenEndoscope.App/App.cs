using OpenEndoscope.App.Camera;
using OpenEndoscope.App.Pages;

namespace OpenEndoscope.App;

public class App : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        UserAppTheme = AppTheme.Dark;
        var camera = new UvcCamera();
        var window = new Window(new NavigationPage(new CameraPage(camera)));
        window.Destroying += (_, _) => camera.Dispose();
        return window;
    }
}
