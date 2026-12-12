using AlbumSelector.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace AlbumSelector.App;

public sealed class FilmstripTile : UserControl
{
    private readonly MainViewModel vm;
    private readonly Image thumbnail = new() { Height = 62, Width = 98, Stretch = Stretch.Uniform };
    private CancellationTokenSource? request;
    private Bitmap? bitmap;
    public FilmstripTile(MainViewModel model)
    {
        vm = model; Width = 108; Height = 88;
        var image = new Grid(); image.Children.Add(thumbnail);
        var kept = new TextBlock { Text = "✓", Foreground = Brushes.Black, Background = new SolidColorBrush(Color.Parse("#DBB681")), Padding = new Thickness(3, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        kept.Bind(IsVisibleProperty, new Binding("IsSelected")); image.Children.Add(kept);
        var name = new TextBlock { FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Brushes.White, Margin = new Thickness(3, 4, 3, 0) };
        name.Bind(TextBlock.TextProperty, new Binding("Name"));
        Content = new StackPanel { Children = { image, name } };
        DataContextChanged += (_, _) => { if (IsAttachedToVisualTree()) Load(); };
    }
    private bool IsAttachedToVisualTree() => TopLevel.GetTopLevel(this) is not null;
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); vm.ThumbnailsInvalidated += Load; Load(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { vm.ThumbnailsInvalidated -= Load; Release(); base.OnDetachedFromVisualTree(e); }
    private void Release() { request?.Cancel(); request?.Dispose(); request = null; thumbnail.Source = null; bitmap?.Dispose(); bitmap = null; }
    private async void Load()
    {
        Release(); if (DataContext is not Photo photo) return;
        ToolTip.SetTip(this, photo.Name); request = new(); var ct = request.Token;
        try
        {
            byte[] bytes = photo.DriveId is null ? await vm.Images.ThumbnailAsync(photo, 160, ct) : await vm.Drive.ThumbnailAsync(photo, ct);
            ct.ThrowIfCancellationRequested(); bitmap = new Bitmap(new MemoryStream(bytes)); thumbnail.Source = bitmap;
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (!ct.IsCancellationRequested) ToolTip.SetTip(this, "Preview unavailable: " + e.Message); }
    }
}
