using Android.Graphics;
using Android.Views;
using Com.Serenegiant.Widget;
using Microsoft.Maui.Handlers;

namespace OpenEndoscope.App.Camera;

/// <summary>The live picture inside the app.</summary>
public class CameraPreview : Microsoft.Maui.Controls.View
{
    public UvcCamera? Camera { get; set; }
}

public class CameraPreviewHandler() : ViewHandler<CameraPreview, AspectRatioTextureView>(ViewMapper)
{
    protected override AspectRatioTextureView CreatePlatformView() => new(Context);

    protected override void ConnectHandler(AspectRatioTextureView platformView)
    {
        base.ConnectHandler(platformView);
        platformView.SurfaceTextureListener = new SurfaceFeed(VirtualView.Camera!, platformView);
    }
}

/// <summary>Sends the camera's picture to a texture view for as long as the view has a surface.</summary>
public sealed class SurfaceFeed(UvcCamera camera, AspectRatioTextureView view)
    : Java.Lang.Object, TextureView.ISurfaceTextureListener
{
    private Surface? _surface;

    public void OnSurfaceTextureAvailable(SurfaceTexture surface, int width, int height)
    {
        _surface = new Surface(surface);
        camera.AttachOutput(_surface, view);
    }

    public bool OnSurfaceTextureDestroyed(SurfaceTexture surface)
    {
        if (_surface is not null) camera.DetachOutput(_surface);
        _surface?.Release();
        _surface = null;
        return true;
    }

    public void OnSurfaceTextureSizeChanged(SurfaceTexture surface, int width, int height) { }

    public void OnSurfaceTextureUpdated(SurfaceTexture surface) { }
}
