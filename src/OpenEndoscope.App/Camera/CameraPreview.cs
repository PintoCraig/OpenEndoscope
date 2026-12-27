using Android.Views;
using Com.Serenegiant.Widget;
using Microsoft.Maui.Handlers;

namespace OpenEndoscope.App.Camera;

/// <summary>The live picture. Hands its Android surface to the camera while it is on screen.</summary>
public class CameraPreview : Microsoft.Maui.Controls.View
{
    public UvcCamera? Camera { get; set; }
}

public class CameraPreviewHandler() : ViewHandler<CameraPreview, AspectRatioSurfaceView>(ViewMapper)
{
    private SurfaceListener? _listener;

    protected override AspectRatioSurfaceView CreatePlatformView() => new(Context);

    protected override void ConnectHandler(AspectRatioSurfaceView platformView)
    {
        base.ConnectHandler(platformView);
        _listener = new SurfaceListener(VirtualView, platformView);
        platformView.Holder!.AddCallback(_listener);
    }

    protected override void DisconnectHandler(AspectRatioSurfaceView platformView)
    {
        platformView.Holder!.RemoveCallback(_listener);
        base.DisconnectHandler(platformView);
    }

    private sealed class SurfaceListener(CameraPreview preview, AspectRatioSurfaceView view)
        : Java.Lang.Object, ISurfaceHolderCallback
    {
        public void SurfaceCreated(ISurfaceHolder holder) => preview.Camera?.AttachSurface(holder.Surface!, view);

        public void SurfaceChanged(ISurfaceHolder holder, Android.Graphics.Format format, int width, int height) { }

        public void SurfaceDestroyed(ISurfaceHolder holder) => preview.Camera?.DetachSurface();
    }
}
