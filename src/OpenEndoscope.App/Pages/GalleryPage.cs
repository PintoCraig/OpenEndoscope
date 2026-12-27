using OpenEndoscope.App.Camera;
using OpenEndoscope.Core;
using Image = Microsoft.Maui.Controls.Image;

namespace OpenEndoscope.App.Pages;

/// <summary>Saved photos and videos; tap one to open, share or delete it.</summary>
public class GalleryPage : ContentPage
{
    public sealed record Item(CaptureFile File, ImageSource? Thumbnail)
    {
        public string Caption => File.Kind == CaptureKind.Video ? "▶ Video" : "";
    }

    private readonly CollectionView _list;

    public GalleryPage()
    {
        Title = "Gallery";
        BackgroundColor = Colors.Black;

        _list = new CollectionView
        {
            ItemsLayout = new GridItemsLayout(3, ItemsLayoutOrientation.Vertical)
            {
                HorizontalItemSpacing = 2,
                VerticalItemSpacing = 2,
            },
            SelectionMode = SelectionMode.Single,
            EmptyView = new Label { Text = "Nothing captured yet", TextColor = Colors.White, Padding = 24 },
            ItemTemplate = new DataTemplate(() =>
            {
                var image = new Image { Aspect = Aspect.AspectFill, HeightRequest = 120 };
                image.SetBinding(Image.SourceProperty, static (Item i) => i.Thumbnail);
                var caption = new Label { TextColor = Colors.White, Margin = 4, VerticalOptions = LayoutOptions.End };
                caption.SetBinding(Label.TextProperty, static (Item i) => i.Caption);
                return new Grid { Children = { image, caption } };
            }),
        };
        _list.SelectionChanged += OnSelected;
        Content = _list;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    private async Task Load() => _list.ItemsSource = await Task.Run(() => CaptureFiles.List(MediaIndex.Folder)
        .Select(f => new Item(f, Thumbnails.For(f)))
        .ToList());

    private async void OnSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not Item item) return;
        _list.SelectedItem = null;

        var file = item.File;
        switch (await DisplayActionSheetAsync(file.Name, "Cancel", "Delete", "Open", "Share"))
        {
            case "Open":
                await Launcher.Default.OpenAsync(new OpenFileRequest(file.Name, new ReadOnlyFile(file.Path)));
                break;
            case "Share":
                await Share.Default.RequestAsync(new ShareFileRequest(file.Name, new ShareFile(file.Path)));
                break;
            case "Delete":
                if (!await DisplayAlertAsync("Delete", $"Delete {file.Name}?", "Delete", "Cancel")) return;
                System.IO.File.Delete(file.Path);
                MediaIndex.Add(file.Path);
                await Load();
                break;
        }
    }
}
