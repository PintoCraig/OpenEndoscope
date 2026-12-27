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
    private Surface? _output;
    private EnhanceRenderer? _renderer;

    public void OnSurfaceTextureAvailable(SurfaceTexture surface, int width, int height)
    {
        _output = new Surface(surface);
        _renderer = new EnhanceRenderer(camera, _output, width, height);
        if (_renderer.Input is { } input) camera.AttachOutput(input, view);
    }

    public bool OnSurfaceTextureDestroyed(SurfaceTexture surface)
    {
        if (_renderer?.Input is { } input) camera.DetachOutput(input);
        _renderer?.Release();
        _output?.Release();
        _renderer = null;
        _output = null;
        return true;
    }

    public void OnSurfaceTextureSizeChanged(SurfaceTexture surface, int width, int height) =>
        _renderer?.Resize(width, height);

    public void OnSurfaceTextureUpdated(SurfaceTexture surface) { }
}
