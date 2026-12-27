using OpenEndoscope.App.Camera;

namespace OpenEndoscope.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureMauiHandlers(h => h.AddHandler<CameraPreview, CameraPreviewHandler>());
        return builder.Build();
    }
}
