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
    // The in-app preview and the floating window can each show the picture.
    private readonly Dictionary<Surface, AspectRatioTextureView> _outputs = [];
    private readonly HashSet<Surface> _added = [];
    private int? _type;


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

    public void AttachOutput(Surface surface, AspectRatioTextureView view)
    {
        _outputs[surface] = view;
        AddOutputs();
    }

    public void DetachOutput(Surface surface)
    {
        if (_added.Remove(surface)) _helper?.RemoveSurface(surface);
        _outputs.Remove(surface);
    }

    public IReadOnlyList<VideoMode> SupportedModes() => IsOpen
        ? VideoMode.Normalize(Sizes().Select(s => new VideoMode(s.Width, s.Height)))
        : [];

    /// <summary>Every format and frame-rate list the camera offers, for all resolutions.</summary>
    public IReadOnlyList<StreamOption> StreamOptions() => IsOpen
        ? Sizes().Select(ToOption).ToList()
        : [];

    public int? Format => _type;
    public int? FrameRate { get; private set; }

    public void SetMode(VideoMode mode) => Restart(mode, _type, FrameRate);

    public void SetStream(int type, int fps)
    {
        if (Mode is { } mode) Restart(mode, type, fps);
    }

    /// <summary>Brightness from 0 to 100, or null if the camera has no brightness control.</summary>
    public int? Brightness
    {
        get => IsOpen && _helper?.UVCControl is { IsBrightnessEnable: true } c ? c.BrightnessPercent : null;
        set
        {
            if (value is { } percent && IsOpen && _helper?.UVCControl is { IsBrightnessEnable: true } c)
                c.BrightnessPercent = percent;
        }
    }

    /// <summary>
    /// Software white balance, contrast and brightness for the screen and saved photos. Videos are
    /// recorded straight from the camera and are not affected.
    /// </summary>
    public bool AutoEnhance
    {
        get => _enhance;
        set
        {
            _enhance = value;
            Preferences.Default.Set("enhance", value);
            Correction = ColorCorrection.None;
        }
    }

    // Read by the renderer threads for every frame.
    private volatile bool _enhance = Preferences.Default.Get("enhance", false);

    /// <summary>What is currently applied on screen; set by the renderer.</summary>
    public ColorCorrection Correction { get; set; } = ColorCorrection.None;

    private void Restart(VideoMode mode, int? type, int? fps)
    {
        if (!IsOpen || IsRecording || _helper is null) return;
        if (PickSize(mode, type, fps) is not { } size) return;

        _helper.StopPreview();
        _helper.PreviewSize = size;
        _helper.StartPreview();

        Remember(mode, size);
        UpdateAspectRatio();
        StateChanged?.Invoke();
    }

    private void Remember(VideoMode mode, Size size)
    {
        Mode = mode;
        _type = size.Type;
        FrameRate = size.Fps;
        Preferences.Default.Set("width", mode.Width);
        Preferences.Default.Set("height", mode.Height);
        Preferences.Default.Set("format", size.Type);
        Preferences.Default.Set("fps", size.Fps);
    }

    private static int? Saved_(string key) =>
        Preferences.Default.ContainsKey(key) ? Preferences.Default.Get(key, 0) : null;

    private static StreamOption ToOption(Size size)
    {
        var rates = size.FpsList?.Cast<object>().Select(o => Convert.ToInt32(o.ToString())).ToList() ?? [];
        return new StreamOption(new VideoMode(size.Width, size.Height), size.Type, rates);
    }

    private Size? PickSize(VideoMode mode, int? type, int? fps)
    {
        var sizes = Sizes().ToList();
        if (StreamOption.Choose(sizes.Select(ToOption), mode, type, fps) is not { } choice) return null;

        var found = sizes.First(s => s.Width == mode.Width && s.Height == mode.Height && s.Type == choice.Option.Type);
        var size = found.Clone()!;
        if (choice.Fps > 0) size.Fps = choice.Fps;
        return size;
    }

    public void SetOrientation(ViewOrientation orientation)
    {
        // Changing the picture's shape would corrupt a running recording.
        if (IsRecording) return;
        Orientation = orientation;
        ApplyOrientation();
        StateChanged?.Invoke();
    }

    /// <summary>Extra clockwise tilt in degrees, applied to the screen picture and to saved photos.</summary>
    public double Tilt { get; set; }

    public void TakePhoto(string path)
    {
        if (!IsOpen || _helper is null) return;
        var options = new IImageCaptureApi.OutputFileOptions.Builder(new Java.IO.File(path)).Build();
        _helper.TakePicture(options, new PhotoCallback(this, path, AutoEnhance ? Correction : null, Tilt));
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
        foreach (var surface in _outputs.Keys.ToList()) DetachOutput(surface);
        _helper?.Release();
        _helper = null;
        IsOpen = IsRecording = false;
    }

    private IEnumerable<Size> Sizes() => _helper?.SupportedSizeList ?? Enumerable.Empty<Size>();

    private void AddOutputs()
    {
        if (!IsOpen || _helper is null) return;
        foreach (var surface in _outputs.Keys)
        {
            if (_added.Add(surface)) _helper.AddSurface(surface, false);
        }
        UpdateAspectRatio();
    }

    private void RemoveOutputs()
    {
        foreach (var surface in _added) _helper?.RemoveSurface(surface);
        _added.Clear();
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
        foreach (var view in _outputs.Values) view.SetAspectRatio(shown.Width, shown.Height);
    }

    private void OnOpened()
    {
        if (_helper is null) return;

        VideoMode? saved = Saved_("width") is { } w && Saved_("height") is { } h ? new VideoMode(w, h) : null;
        var mode = VideoMode.Choose(Sizes().Select(x => new VideoMode(x.Width, x.Height)), saved);
        var size = mode is { } m ? PickSize(m, Saved_("format"), Saved_("fps")) : null;
        if (size is not null) _helper.PreviewSize = size;

        _helper.StartPreview();
        _helper.SetButtonCallback(new ButtonCallback(this));

        var actual = _helper.PreviewSize;
        Mode = actual is null ? mode : new VideoMode(actual.Width, actual.Height);
        _type = actual?.Type;
        FrameRate = actual?.Fps;
        IsOpen = true;
        ApplyOrientation();
        AddOutputs();
        StateChanged?.Invoke();
    }

    private void OnClosed()
    {
        RemoveOutputs();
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

    private sealed class PhotoCallback(UvcCamera camera, string path, ColorCorrection? correction, double tilt)
        : Java.Lang.Object, IImageCaptureApi.IOnImageCaptureCallback
    {
        public void OnImageSaved(IImageCaptureApi.OutputFileResults results)
        {
            Photos.Adjust(path, correction, tilt);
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
