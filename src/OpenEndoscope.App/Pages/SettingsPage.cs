using OpenEndoscope.App.Camera;
using OpenEndoscope.Core;

namespace OpenEndoscope.App.Pages;

public class SettingsPage : ContentPage
{
    private const string Repository = "https://github.com/PintoCraig/OpenEndoscope";

    private readonly UvcCamera _camera;

    public SettingsPage(UvcCamera camera)
    {
        _camera = camera;
        Title = "Settings";
        BackgroundColor = Colors.Black;
        SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container);

        // The app is dark throughout; the default control colours assume a light page.
        var text = new Style(typeof(Label)) { Setters = { new Setter { Property = Label.TextColorProperty, Value = Colors.White } } };
        var buttons = new Style(typeof(Button))
        {
            Setters =
            {
                new Setter { Property = Button.TextColorProperty, Value = Colors.White },
                new Setter { Property = Button.BackgroundColorProperty, Value = Color.FromArgb("#2D3E50") },
            },
        };
        var pickers = new Style(typeof(Picker)) { Setters = { new Setter { Property = Picker.TextColorProperty, Value = Colors.White } } };
        Resources = new ResourceDictionary { text, buttons, pickers };

        var cacheSize = new Label();
        void ShowCacheSize() => cacheSize.Text = $"Temporary files (thumbnails): {CacheBytes() / 1024.0:0} KB";
        ShowCacheSize();
        var clear = new Button { Text = "Clear cache" };
        clear.Clicked += (_, _) =>
        {
            ClearCache();
            ShowCacheSize();
        };

        var source = new Button { Text = "Source code on GitHub" };
        source.Clicked += async (_, _) => await Browser.Default.OpenAsync(Repository, BrowserLaunchMode.External);

        var layout = new VerticalStackLayout { Padding = 20, Spacing = 10 };
        layout.Add(Heading("Video"));
        AddVideoSettings(layout);
        layout.Add(Heading("Storage"));
        layout.Add(new Label { Text = "Photos and videos are in DCIM/OpenEndoscope. Clearing the cache keeps them." });
        layout.Add(cacheSize);
        layout.Add(clear);
        layout.Add(Heading("About"));
        layout.Add(new Label { Text = $"OpenEndoscope {AppInfo.Current.VersionString}" });
        layout.Add(new Label { Text = "An offline, open-source viewer for USB endoscopes. No ads, no tracking. Licensed Apache-2.0." });
        layout.Add(new Label { Text = Repository, FontSize = 12 });
        layout.Add(source);
        Content = new ScrollView { Content = layout };
    }

    private void AddVideoSettings(VerticalStackLayout layout)
    {
        var options = _camera.StreamOptions().Where(o => o.Mode == _camera.Mode).ToList();
        if (options.Count == 0)
        {
            layout.Add(new Label { Text = "Connect a camera to see its image formats and frame rates." });
            return;
        }

        var formats = options.Select(o => o.Type).Distinct().ToList();
        var format = new Picker { Title = "Image format", ItemsSource = formats.Select(StreamOption.FormatName).ToList() };
        format.SelectedIndex = Math.Max(0, formats.IndexOf(_camera.Format ?? formats[0]));

        var rate = new Picker { Title = "Frames per second" };
        var updating = false;
        void FillRates()
        {
            updating = true;
            var rates = options.First(o => o.Type == formats[format.SelectedIndex]).FrameRates.Order().ToList();
            rate.ItemsSource = rates.Select(r => $"{r} fps").ToList();
            rate.SelectedIndex = rates.IndexOf(_camera.FrameRate ?? 0) is var i and >= 0 ? i : rates.Count - 1;
            rate.IsEnabled = rates.Count > 1;
            updating = false;
        }
        void Apply()
        {
            if (updating || rate.SelectedIndex < 0) return;
            var rates = options.First(o => o.Type == formats[format.SelectedIndex]).FrameRates.Order().ToList();
            _camera.SetStream(formats[format.SelectedIndex], rates[rate.SelectedIndex]);
        }

        FillRates();
        format.IsEnabled = formats.Count > 1;
        format.SelectedIndexChanged += (_, _) =>
        {
            FillRates();
            Apply();
        };
        rate.SelectedIndexChanged += (_, _) => Apply();

        layout.Add(new Label { Text = $"At {_camera.Mode}:" });
        layout.Add(new Label { Text = "Image format" });
        layout.Add(format);
        layout.Add(new Label { Text = "Frames per second" });
        layout.Add(rate);
    }

    private static Label Heading(string text) =>
        new() { Text = text, FontSize = 20, FontAttributes = FontAttributes.Bold, Margin = new Thickness(0, 12, 0, 0) };

    private static long CacheBytes() => new DirectoryInfo(FileSystem.CacheDirectory)
        .EnumerateFiles("*", SearchOption.AllDirectories)
        .Sum(f => f.Length);

    private static void ClearCache()
    {
        var cache = new DirectoryInfo(FileSystem.CacheDirectory);
        foreach (var file in cache.EnumerateFiles("*", SearchOption.AllDirectories)) file.Delete();
    }
}
