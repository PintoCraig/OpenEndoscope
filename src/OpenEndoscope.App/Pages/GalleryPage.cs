using System.ComponentModel;
using OpenEndoscope.App.Camera;
using OpenEndoscope.Core;

namespace OpenEndoscope.App.Pages;

/// <summary>
/// Saved photos and videos by day. Tap one to open, share or delete it, or select several.
/// In picking mode it shows photos only and returns the one tapped.
/// </summary>
public class GalleryPage : ContentPage
{
    public sealed class Item(CaptureFile file, ImageSource? thumbnail) : INotifyPropertyChanged
    {
        private bool _selected;

        public CaptureFile File => file;
        public ImageSource? Thumbnail => thumbnail;
        public string Caption => file.Kind == CaptureKind.Video ? "▶ Video" : "";

        public bool IsSelected
        {
            get => _selected;
            set
            {
                _selected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    public sealed class Day(string title, IEnumerable<Item> items) : List<Item>(items)
    {
        public string Title => title;
    }

    private readonly Action<CaptureFile>? _pick;
    private readonly CollectionView _list;
    private List<Day> _days = [];
    private bool _selecting;

    public GalleryPage(Action<CaptureFile>? pick = null)
    {
        _pick = pick;
        BackgroundColor = Colors.Black;
        SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container);

        _list = new CollectionView
        {
            IsGrouped = true,
            ItemsLayout = new GridItemsLayout(3, ItemsLayoutOrientation.Vertical)
            {
                HorizontalItemSpacing = 2,
                VerticalItemSpacing = 2,
            },
            EmptyView = new Label { Text = "Nothing captured yet", TextColor = Colors.White, Padding = 24 },
            GroupHeaderTemplate = new DataTemplate(() =>
            {
                var title = new Label { TextColor = Colors.White, FontSize = 16, Padding = new Thickness(8, 12, 8, 4) };
                title.SetBinding(Label.TextProperty, static (Day d) => d.Title);
                return title;
            }),
            ItemTemplate = new DataTemplate(Tile),
        };
        Content = _list;
        UpdateToolbar();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    private View Tile()
    {
        var image = new Image { Aspect = Aspect.AspectFill, HeightRequest = 120 };
        image.SetBinding(Image.SourceProperty, static (Item i) => i.Thumbnail);
        var caption = new Label { TextColor = Colors.White, Margin = 4, VerticalOptions = LayoutOptions.End };
        caption.SetBinding(Label.TextProperty, static (Item i) => i.Caption);
        var mark = new Label
        {
            Text = "✓",
            FontSize = 40,
            TextColor = Color.FromArgb("#FFB300"),
            BackgroundColor = Color.FromArgb("#90000000"),
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
        };
        mark.SetBinding(IsVisibleProperty, static (Item i) => i.IsSelected);

        var tile = new Grid { Children = { image, caption, mark } };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            if (tile.BindingContext is Item item) await Tapped(item);
        };
        tile.GestureRecognizers.Add(tap);
        return tile;
    }

    private async Task Load()
    {
        var picking = _pick is not null;
        _days = await Task.Run(() => CaptureGroups
            .ByDay(CaptureFiles.List(MediaIndex.Folder).Where(f => !picking || f.Kind == CaptureKind.Photo), DateTime.Now)
            .Select(g => new Day(g.Title, g.Files.Select(f => new Item(f, Thumbnails.For(f)))))
            .ToList());
        _list.ItemsSource = _days;
        UpdateToolbar();
    }

    private List<Item> Selected() => _days.SelectMany(d => d).Where(i => i.IsSelected).ToList();

    private void SetSelecting(bool selecting)
    {
        _selecting = selecting;
        foreach (var item in _days.SelectMany(d => d)) item.IsSelected = false;
        UpdateToolbar();
    }

    private void UpdateToolbar()
    {
        ToolbarItems.Clear();
        if (_pick is not null)
        {
            Title = "Pick a photo";
            return;
        }
        if (!_selecting)
        {
            Title = "Gallery";
            ToolbarItems.Add(new ToolbarItem("Select", null, () => SetSelecting(true)));
            return;
        }
        Title = $"{Selected().Count} selected";
        ToolbarItems.Add(new ToolbarItem("Share", null, async () => await Share(Selected())));
        ToolbarItems.Add(new ToolbarItem("Delete", null, async () => await Delete(Selected())));
        ToolbarItems.Add(new ToolbarItem("Cancel", null, () => SetSelecting(false)));
    }

    private async Task Tapped(Item item)
    {
        if (_pick is not null)
        {
            _pick(item.File);
            await Navigation.PopAsync();
            return;
        }
        if (_selecting)
        {
            item.IsSelected = !item.IsSelected;
            UpdateToolbar();
            return;
        }

        var file = item.File;
        switch (await DisplayActionSheetAsync(file.Name, "Cancel", "Delete", "Open", "Share"))
        {
            case "Open":
                await Launcher.Default.OpenAsync(new OpenFileRequest(file.Name, new ReadOnlyFile(file.Path)));
                break;
            case "Share":
                await Share([item]);
                break;
            case "Delete":
                await Delete([item]);
                break;
        }
    }

    private static async Task Share(IReadOnlyList<Item> items)
    {
        if (items.Count == 0) return;
        var files = items.Select(i => new ShareFile(i.File.Path)).ToList();
        await Microsoft.Maui.ApplicationModel.DataTransfer.Share.Default.RequestAsync(
            new ShareMultipleFilesRequest("Share captures", files));
    }

    private async Task Delete(IReadOnlyList<Item> items)
    {
        if (items.Count == 0) return;
        var what = items.Count == 1 ? items[0].File.Name : $"{items.Count} files";
        if (!await DisplayAlertAsync("Delete", $"Delete {what}?", "Delete", "Cancel")) return;

        foreach (var item in items)
        {
            System.IO.File.Delete(item.File.Path);
            MediaIndex.Add(item.File.Path);
        }
        _selecting = false;
        await Load();
    }
}
