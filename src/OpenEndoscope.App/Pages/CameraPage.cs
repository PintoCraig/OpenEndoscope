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
    private ImageButton? _enhance;
    private readonly Button _photoMode;
    private readonly Button _videoMode;
    private readonly Button _shutter;
    private readonly ImageButton _gallery;
    private readonly IDispatcherTimer _clock;
    private readonly CameraPreview _preview;
    private readonly Grid _stage;
    private readonly Grid _compare;
    private readonly Image _reference;
    private readonly VerticalStackLayout _anglePanel;
    private readonly VerticalStackLayout _brightnessPanel;
    private readonly Slider _brightness;
    private DateTime _recordingStarted;
    private CaptureKind _kind = CaptureKind.Photo;
    private int _toastId;

    public CameraPage(UvcCamera camera)
    {
        _camera = camera;
        NavigationPage.SetHasNavigationBar(this, false);
        BackgroundColor = Colors.Black;
        // Keeps the controls clear of the status bar, navigation bar and screen cut-outs.
        SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container);

        _preview = new CameraPreview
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
        _timer.Margin = new Thickness(0, 130, 0, 0);

        _resolution = TextButton("Resolution", ChooseResolution);
        var topBar = new VerticalStackLayout
        {
            Spacing = 8,
            Padding = 8,
            VerticalOptions = LayoutOptions.Start,
            Children =
            {
                Row(
                    Icon("rotate.png", "Rotate 90 degrees", () => Turn(o => o.RotateClockwise())),
                    Icon("mirror.png", "Mirror", () => Turn(o => o.ToggleMirror())),
                    Icon("flip.png", "Flip", () => Turn(o => o.ToggleFlip())),
                    Icon("angle.png", "Free angle", () => Toggle(_anglePanel!)),
                    Icon("brightness.png", "Brightness", ShowBrightness)),
                Row(
                    (_enhance = Icon("enhance.png", "Auto brightness, contrast and white balance", ToggleEnhance)),
                    Icon("compare.png", "Compare with a photo", PickReference),
                    Icon("floating.png", "Floating window", Float),
                    Icon("settings.png", "Settings", OpenSettings),
                    _resolution),
            },
        };

        var dial = new AngleDial();
        dial.AngleChanged += angle =>
        {
            _camera.Tilt = angle;
            _preview.Rotation = angle;
        };
        _anglePanel = Panel(dial, TextButton("Reset", () => dial.Angle = 0));

        _brightness = new Slider { Minimum = 0, Maximum = 100, WidthRequest = 260 };
        _brightness.ValueChanged += (_, e) => _camera.Brightness = (int)e.NewValue;
        _brightnessPanel = Panel(Text("Brightness", 14), _brightness);

        _reference = new Image { Aspect = Aspect.AspectFit };
        var closeCompare = TextButton("✕ Stop comparing", () => SetReference(null));
        closeCompare.HorizontalOptions = LayoutOptions.Center;
        closeCompare.VerticalOptions = LayoutOptions.Start;
        _compare = new Grid { Children = { _reference, closeCompare }, IsVisible = false };

        // Holds the reference photo and the live picture, one above the other or side by side.
        _stage = new Grid { IsClippedToBounds = true };
        _stage.Children.Add(_compare);
        _stage.Children.Add(_preview);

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

        Content = new Grid { Children = { _stage, _hint, _toast, _timer, topBar, bottomBar, _anglePanel, _brightnessPanel } };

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
        var storage = OperatingSystem.IsAndroidVersionAtLeast(30)
            ? PermissionStatus.Granted
            : await Permissions.RequestAsync<Permissions.StorageWrite>();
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

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        ArrangeStage();
    }

    private void ArrangeStage()
    {
        var comparing = _compare.IsVisible;
        var sideBySide = Width > Height;
        _stage.Margin = comparing ? new Thickness(0, 124, 0, 160) : 0;
        _stage.RowDefinitions.Clear();
        _stage.ColumnDefinitions.Clear();
        if (comparing && sideBySide)
        {
            _stage.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            _stage.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }
        else if (comparing)
        {
            _stage.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            _stage.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        }
        Grid.SetRow(_preview, comparing && !sideBySide ? 1 : 0);
        Grid.SetColumn(_preview, comparing && sideBySide ? 1 : 0);
    }

    private void SetReference(string? path)
    {
        _reference.Source = path is null ? null : ImageSource.FromFile(path);
        _compare.IsVisible = path is not null;
        ArrangeStage();
    }

    private async void PickReference() =>
        await Navigation.PushAsync(new GalleryPage(file => SetReference(file.Path)));

    private async void OpenSettings() => await Navigation.PushAsync(new SettingsPage(_camera));

    private void Float()
    {
        if (!_camera.IsOpen)
        {
            ShowToast("No camera connected");
        }
        else if (!FloatingWindow.IsAllowed)
        {
            ShowToast("Allow OpenEndoscope to display over other apps, then try again");
            FloatingWindow.AskPermission();
        }
        else
        {
            FloatingWindow.Show(_camera);
            Platform.CurrentActivity?.MoveTaskToBack(true);
        }
    }

    private void ToggleEnhance()
    {
        _camera.AutoEnhance = !_camera.AutoEnhance;
        ShowToast(_camera.AutoEnhance ? "Auto picture on (not applied to videos)" : "Auto picture off");
        Refresh();
    }

    private void Toggle(VisualElement panel)
    {
        var show = !panel.IsVisible;
        _anglePanel.IsVisible = _brightnessPanel.IsVisible = false;
        panel.IsVisible = show;
    }

    private void ShowBrightness()
    {
        if (!_brightnessPanel.IsVisible)
        {
            if (_camera.Brightness is not { } current)
            {
                ShowToast(_camera.IsOpen ? "This camera has no brightness control" : "No camera connected");
                return;
            }
            _brightness.Value = current;
        }
        Toggle(_brightnessPanel);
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
        _enhance!.BackgroundColor = Color.FromArgb(_camera.AutoEnhance ? "#FFB300" : "#80000000");
        if (!_camera.IsOpen)
        {
            _brightnessPanel.IsVisible = false;
            FloatingWindow.Hide();
        }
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

    private static HorizontalStackLayout Row(params View[] children)
    {
        var row = new HorizontalStackLayout { Spacing = 12, HorizontalOptions = LayoutOptions.Center };
        foreach (var child in children) row.Children.Add(child);
        return row;
    }

    private static VerticalStackLayout Panel(params View[] children)
    {
        var panel = new VerticalStackLayout
        {
            Spacing = 8,
            IsVisible = false,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 0, 0, 170),
        };
        foreach (var child in children)
        {
            child.HorizontalOptions = LayoutOptions.Center;
            panel.Children.Add(child);
        }
        return panel;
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
