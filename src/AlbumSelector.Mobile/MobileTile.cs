using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace AlbumSelector.Mobile;

public sealed class MobileTile : UserControl
{
    private static readonly ImageService Images = new(Path.Combine(AppPaths.Cache, "mobile-thumbs"), 1);
    private readonly Image image = new() { Stretch = Stretch.Uniform };
    private CancellationTokenSource? request;
    private Bitmap? bitmap;
    private bool attached;
    private MobileWorkspace? owner;
    private readonly Border frame = new() { BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent };
    private readonly TextBlock best = new() { Name = "BestChoiceBadge", Text = "★ Best", FontSize = 10, Foreground = Brushes.White, Background = Brushes.DarkGreen, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };
    private readonly TextBlock duplicate = new() { Name = "DuplicateBadge", Text = "Duplicate", FontSize = 10, Foreground = Brushes.White, Background = Brushes.SaddleBrown, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };
    public MobileTile()
    {
        var overlay = new Grid(); overlay.Children.Add(image); overlay.Children.Add(best); overlay.Children.Add(duplicate); frame.Child = overlay; Content = frame;
        AttachedToVisualTree += (_, _) => { attached = true; owner = this.FindAncestorOfType<MobileView>()?.DataContext as MobileWorkspace; if (owner is not null) owner.ThumbnailMarkersChanged += UpdateMarkers; UpdateMarkers(); Load(); };
        DetachedFromVisualTree += (_, _) => { attached = false; if (owner is not null) owner.ThumbnailMarkersChanged -= UpdateMarkers; owner = null; Clear(); };
        DataContextChanged += (_, _) => { if (attached) { UpdateMarkers(); Load(); } };
    }
    private void UpdateMarkers()
    {
        best.IsVisible = DataContext is Photo p && owner?.IsBestChoice(p) == true;
        duplicate.IsVisible = DataContext is Photo q && owner?.IsDuplicate(q) == true;
        frame.BorderBrush = best.IsVisible ? Brushes.SeaGreen : duplicate.IsVisible ? Brushes.Peru : Brushes.Transparent;
    }
    private void Clear()
    {
        request?.Cancel(); request?.Dispose(); request = null;
        image.Source = null; bitmap?.Dispose(); bitmap = null;
    }
    private async void Load()
    {
        Clear(); if (DataContext is not Photo photo) return;
        request = new(); var ct = request.Token;
        try
        {
            var bytes = await Images.ThumbnailAsync(photo, 240, ct);
            ct.ThrowIfCancellationRequested();
            using var stream = new MemoryStream(bytes); bitmap = new Bitmap(stream); image.Source = bitmap;
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) { }
    }
}
