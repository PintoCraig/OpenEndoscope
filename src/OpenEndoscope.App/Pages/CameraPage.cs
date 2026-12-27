using OpenEndoscope.App.Camera;
using OpenEndoscope.Core;

namespace OpenEndoscope.App.Pages;

/// <summary>Full-screen live view with view controls at the top and capture controls at the bottom.</summary>
public class CameraPage : ContentPage
{
    private readonly UvcCamera _camera;
    private readonly Label _hint;
    private readonly Label _toast;
    private readonly Label _timer;
    private readonly Button _resolution;
    private readonly Button _photoMode;
    private readonly Button _videoMode;
    private readonly Button _shutter;
    private readonly ImageButton _gallery;
    private readonly IDispatcherTimer _clock;
    private DateTime _recordingStarted;
    private CaptureKind _kind = CaptureKind.Photo;
    private int _toastId;

    public CameraPage(UvcCamera camera)
    {
        _camera = camera;
        NavigationPage.SetHasNavigationBar(this, false);
        BackgroundColor = Colors.Black;

        var preview = new CameraPreview
        {
            Camera = camera,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };

        _hint = Text("Plug in a USB camera", 18);
        _hint.VerticalOptions = LayoutOptions.Center;
        _toast = Text("", 14);
        _toast.VerticalOptions = LayoutOptions.End;
        _toast.Margin = new Thickness(0, 0, 0, 170);
        _timer = Text("", 16);
        _timer.TextColor = Color.FromArgb("#FF5252");
        _timer.VerticalOptions = LayoutOptions.Start;
        _timer.Margin = new Thickness(0, 72, 0, 0);

        _resolution = TextButton("Resolution", ChooseResolution);
        var topBar = new HorizontalStackLayout
        {
            Spacing = 12,
            Padding = 8,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            Children =
            {
                Icon("rotate.png", "Rotate", () => Turn(o => o.RotateClockwise())),
                Icon("mirror.png", "Mirror", () => Turn(o => o.ToggleMirror())),
                Icon("flip.png", "Flip", () => Turn(o => o.ToggleFlip())),
                _resolution,
            },
        };

        _photoMode = TextButton("Photo", () => SelectKind(CaptureKind.Photo));
        _videoMode = TextButton("Video", () => SelectKind(CaptureKind.Video));
        _shutter = new Button
        {
            WidthRequest = 72,
            HeightRequest = 72,
            CornerRadius = 36,
            BorderWidth = 4,
            BorderColor = Colors.White,
        };
        SemanticProperties.SetDescription(_shutter, "Capture");
        _shutter.Clicked += (_, _) => Capture();

        _gallery = Icon("gallery.png", "Gallery", OpenGallery);
        _gallery.WidthRequest = _gallery.HeightRequest = 56;
        _gallery.Aspect = Aspect.AspectFill;
        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
            },
        };
        row.Add(_gallery, 0);
        row.Add(_shutter, 1);

        var bottomBar = new VerticalStackLayout
        {
            Spacing = 8,
            Padding = new Thickness(16, 8, 16, 16),
            VerticalOptions = LayoutOptions.End,
            Children =
            {
                new HorizontalStackLayout
                {
                    Spacing = 16,
                    HorizontalOptions = LayoutOptions.Center,
                    Children = { _photoMode, _videoMode },
                },
                row,
            },
        };

        Content = new Grid { Children = { preview, _hint, _toast, _timer, topBar, bottomBar } };

        _clock = Dispatcher.CreateTimer();
        _clock.Interval = TimeSpan.FromMilliseconds(500);
        _clock.Tick += (_, _) => _timer.Text = "● " + CaptureFiles.FormatDuration(DateTime.Now - _recordingStarted);

        _camera.StateChanged += Refresh;
        _camera.Message += ShowToast;
        _camera.ShutterPressed += Capture;
        _camera.Saved += ShowLatestCapture;
        Refresh();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        DeviceDisplay.Current.KeepScreenOn = true;

        var camera = await Permissions.RequestAsync<Permissions.Camera>();
        var storage = await Permissions.RequestAsync<Permissions.StorageWrite>();
        if (camera != PermissionStatus.Granted || storage != PermissionStatus.Granted)
        {
            _hint.Text = "Camera and storage permissions are needed. Grant them in Android settings.";
            return;
        }
        _camera.Start();
        Refresh();
        ShowLatestCapture();
    }

    protected override void OnDisappearing()
    {
        _camera.StopRecording();
        DeviceDisplay.Current.KeepScreenOn = false;
        base.OnDisappearing();
    }

    private void Turn(Func<ViewOrientation, ViewOrientation> change) => _camera.SetOrientation(change(_camera.Orientation));

    private void SelectKind(CaptureKind kind)
    {
        if (_camera.IsRecording) return;
        _kind = kind;
        Refresh();
    }

    private void Capture()
    {
        if (!_camera.IsOpen)
        {
            ShowToast("No camera connected");
            return;
        }
        if (_camera.IsRecording)
        {
            _camera.StopRecording();
            return;
        }

        Directory.CreateDirectory(MediaIndex.Folder);
        var path = CaptureFiles.NewPath(MediaIndex.Folder, _kind, DateTime.Now);
        if (_kind == CaptureKind.Photo)
        {
            _camera.TakePhoto(path);
        }
        else
        {
            _recordingStarted = DateTime.Now;
            _camera.StartRecording(path);
        }
    }

    private async void ChooseResolution()
    {
        var modes = _camera.SupportedModes();
        if (modes.Count == 0 || _camera.IsRecording) return;

        var choice = await DisplayActionSheetAsync("Resolution", "Cancel", null, modes.Select(m => m.ToString()).ToArray());
        foreach (var mode in modes)
        {
            if (mode.ToString() == choice) _camera.SetMode(mode);
        }
    }

    /// <summary>Puts the newest photo or video on the gallery button.</summary>
    private async void ShowLatestCapture()
    {
        var thumbnail = await Task.Run(() => CaptureFiles.List(MediaIndex.Folder) is [var latest, ..]
            ? Thumbnails.For(latest)
            : null);
        _gallery.Source = thumbnail ?? "gallery.png";
        _gallery.Padding = thumbnail is null ? 10 : 0;
    }

    private async void OpenGallery() => await Navigation.PushAsync(new GalleryPage());

    private void Refresh()
    {
        _hint.IsVisible = !_camera.IsOpen;
        _resolution.Text = _camera.Mode?.ToString() ?? "Resolution";
        _photoMode.TextColor = _kind == CaptureKind.Photo ? Colors.Yellow : Colors.White;
        _videoMode.TextColor = _kind == CaptureKind.Video ? Colors.Yellow : Colors.White;
        _shutter.BackgroundColor = _kind == CaptureKind.Photo ? Colors.White : Color.FromArgb("#FF5252");
        _shutter.CornerRadius = _camera.IsRecording ? 12 : 36;
        _timer.IsVisible = _camera.IsRecording;

        if (_camera.IsRecording && !_clock.IsRunning)
        {
            _timer.Text = "● 00:00";
            _clock.Start();
        }
        else if (!_camera.IsRecording)
        {
            _clock.Stop();
        }
    }

    private async void ShowToast(string message)
    {
        var id = ++_toastId;
        _toast.Text = message;
        await Task.Delay(2500);
        if (id == _toastId) _toast.Text = "";
    }

    private static Label Text(string text, double size) => new()
    {
        Text = text,
        FontSize = size,
        TextColor = Colors.White,
        HorizontalOptions = LayoutOptions.Center,
        HorizontalTextAlignment = TextAlignment.Center,
        InputTransparent = true,
    };

    private static Button TextButton(string text, Action action)
    {
        var button = new Button { Text = text, TextColor = Colors.White, BackgroundColor = Color.FromArgb("#80000000") };
        button.Clicked += (_, _) => action();
        return button;
    }

    private static ImageButton Icon(string source, string description, Action action)
    {
        var button = new ImageButton
        {
            Source = source,
            WidthRequest = 48,
            HeightRequest = 48,
            Padding = 10,
            CornerRadius = 24,
            BackgroundColor = Color.FromArgb("#80000000"),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };
        SemanticProperties.SetDescription(button, description);
        button.Clicked += (_, _) => action();
        return button;
    }
}
