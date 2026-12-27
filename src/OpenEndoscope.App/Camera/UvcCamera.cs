using Android.Hardware.Usb;
using Android.Views;
using Com.Herohan.Uvcapp;
using Com.Serenegiant.Usb;
using Com.Serenegiant.Widget;
using OpenEndoscope.Core;
using Size = Com.Serenegiant.Usb.Size;

namespace OpenEndoscope.App.Camera;

/// <summary>
/// One USB video camera. All members and events are used on the main thread, which is also
/// where the underlying library raises its callbacks.
/// </summary>
public sealed class UvcCamera : IDisposable
{
    private CameraHelper? _helper;
    private Surface? _surface;
    private AspectRatioSurfaceView? _view;
    private bool _surfaceAdded;

    public bool IsOpen { get; private set; }
    public bool IsRecording { get; private set; }
    public VideoMode? Mode { get; private set; }
    public ViewOrientation Orientation { get; private set; }

    public event Action? StateChanged;
    public event Action<string>? Message;
    /// <summary>The physical button on the camera was pressed.</summary>
    public event Action? ShutterPressed;
    /// <summary>A photo or video has finished saving.</summary>
    public event Action? Saved;

    /// <summary>Starts watching for cameras. Call once permissions are granted.</summary>
    public void Start()
    {
        if (_helper is not null) return;
        _helper = new CameraHelper();
        _helper.SetStateCallback(new StateCallback(this));
    }

    public void AttachSurface(Surface surface, AspectRatioSurfaceView view)
    {
        _surface = surface;
        _view = view;
        AddSurfaceIfReady();
    }

    public void DetachSurface()
    {
        if (_surfaceAdded) _helper?.RemoveSurface(_surface);
        _surfaceAdded = false;
        _surface = null;
        _view = null;
    }

    public IReadOnlyList<VideoMode> SupportedModes() => IsOpen
        ? VideoMode.Normalize(Sizes().Select(s => new VideoMode(s.Width, s.Height)))
        : [];

    public void SetMode(VideoMode mode)
    {
        if (!IsOpen || IsRecording || _helper is null) return;
        if (FindSize(mode) is not { } size) return;

        _helper.StopPreview();
        _helper.PreviewSize = size;
        _helper.StartPreview();

        Mode = mode;
        Preferences.Default.Set("width", mode.Width);
        Preferences.Default.Set("height", mode.Height);
        UpdateAspectRatio();
        StateChanged?.Invoke();
    }

    public void SetOrientation(ViewOrientation orientation)
    {
        // Changing the picture's shape would corrupt a running recording.
        if (IsRecording) return;
        Orientation = orientation;
        ApplyOrientation();
        StateChanged?.Invoke();
    }

    public void TakePhoto(string path)
    {
        if (!IsOpen || _helper is null) return;
        var options = new IImageCaptureApi.OutputFileOptions.Builder(new Java.IO.File(path)).Build();
        _helper.TakePicture(options, new PhotoCallback(this, path));
    }

    public void StartRecording(string path)
    {
        if (!IsOpen || IsRecording || _helper is null) return;

        var config = _helper.VideoCaptureConfig!;
        config.SetAudioCaptureEnable(false);
        _helper.VideoCaptureConfig = config;

        var options = new VideoCapture.OutputFileOptions.Builder(new Java.IO.File(path)).Build();
        IsRecording = true;
        _helper.StartRecording(options, new RecordingCallback(this, path));
        StateChanged?.Invoke();
    }

    public void StopRecording()
    {
        if (IsRecording) _helper?.StopRecording();
    }

    public void Dispose()
    {
        StopRecording();
        DetachSurface();
        _helper?.Release();
        _helper = null;
        IsOpen = IsRecording = false;
    }

    private IEnumerable<Size> Sizes() => _helper?.SupportedSizeList ?? Enumerable.Empty<Size>();

    private Size? FindSize(VideoMode mode) =>
        Sizes().FirstOrDefault(s => s.Width == mode.Width && s.Height == mode.Height);

    private void AddSurfaceIfReady()
    {
        if (!IsOpen || _surface is null || _surfaceAdded) return;
        _helper?.AddSurface(_surface, false);
        _surfaceAdded = true;
        UpdateAspectRatio();
    }

    private void ApplyOrientation()
    {
        if (IsOpen && _helper?.PreviewConfig is { } config)
        {
            config.SetRotation(Orientation.Rotation);
            config.SetMirror(Orientation.MirrorBits);
            _helper.PreviewConfig = config;
        }
        UpdateAspectRatio();
    }

    private void UpdateAspectRatio()
    {
        if (Mode is not { } mode) return;
        var shown = Orientation.Apply(mode);
        _view?.SetAspectRatio(shown.Width, shown.Height);
    }

    private void OnOpened()
    {
        if (_helper is null) return;

        VideoMode? saved = Preferences.Default.ContainsKey("width")
            ? new VideoMode(Preferences.Default.Get("width", 0), Preferences.Default.Get("height", 0))
            : null;
        var mode = VideoMode.Choose(Sizes().Select(s => new VideoMode(s.Width, s.Height)), saved);
        if (mode is { } m && FindSize(m) is { } size) _helper.PreviewSize = size;

        _helper.StartPreview();
        _helper.SetButtonCallback(new ButtonCallback(this));

        var actual = _helper.PreviewSize;
        Mode = actual is null ? mode : new VideoMode(actual.Width, actual.Height);
        IsOpen = true;
        ApplyOrientation();
        AddSurfaceIfReady();
        StateChanged?.Invoke();
    }

    private void OnClosed()
    {
        if (_surfaceAdded) _helper?.RemoveSurface(_surface);
        _surfaceAdded = false;
        IsOpen = IsRecording = false;
        Mode = null;
        StateChanged?.Invoke();
    }

    private void Report(string message) => MainThread.BeginInvokeOnMainThread(() => Message?.Invoke(message));

    private sealed class StateCallback(UvcCamera camera) : Java.Lang.Object, ICameraHelper.IStateCallback
    {
        // Selecting the device makes Android ask the user for USB permission.
        public void OnAttach(UsbDevice? device) => camera._helper?.SelectDevice(device);

        public void OnDeviceOpen(UsbDevice? device, bool isFirstOpen) => camera._helper?.OpenCamera();

        public void OnCameraOpen(UsbDevice? device) => camera.OnOpened();

        public void OnCameraClose(UsbDevice? device) => camera.OnClosed();

        public void OnDeviceClose(UsbDevice? device) { }

        public void OnDetach(UsbDevice? device) => camera.OnClosed();

        public void OnCancel(UsbDevice? device) => camera.Report("USB permission was not granted. Replug the camera to try again.");
    }

    private sealed class PhotoCallback(UvcCamera camera, string path)
        : Java.Lang.Object, IImageCaptureApi.IOnImageCaptureCallback
    {
        public void OnImageSaved(IImageCaptureApi.OutputFileResults results)
        {
            MediaIndex.Add(path);
            MainThread.BeginInvokeOnMainThread(() => camera.Saved?.Invoke());
            camera.Report("Photo saved");
        }

        public void OnError(int code, string message, Java.Lang.Throwable? cause) =>
            camera.Report($"Photo failed: {message}");
    }

    private sealed class RecordingCallback(UvcCamera camera, string path)
        : Java.Lang.Object, VideoCapture.IOnVideoCaptureCallback
    {
        public void OnStart() { }

        public void OnVideoSaved(VideoCapture.OutputFileResults results)
        {
            MediaIndex.Add(path);
            MainThread.BeginInvokeOnMainThread(() => camera.Saved?.Invoke());
            Finish("Video saved");
        }

        public void OnError(int code, string message, Java.Lang.Throwable? cause) => Finish($"Recording failed: {message}");

        private void Finish(string text) => MainThread.BeginInvokeOnMainThread(() =>
        {
            camera.IsRecording = false;
            camera.StateChanged?.Invoke();
            camera.Message?.Invoke(text);
        });
    }

    private sealed class ButtonCallback(UvcCamera camera) : Java.Lang.Object, IButtonCallback
    {
        public void OnButton(int button, int state)
        {
            if (state == 1) MainThread.BeginInvokeOnMainThread(() => camera.ShutterPressed?.Invoke());
        }
    }
}
