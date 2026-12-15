using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia;
using Avalonia.Layout;
using Avalonia.VisualTree;
using System.ComponentModel;

namespace AlbumSelector.Mobile;

public sealed class MobileTile : UserControl
{
    private static readonly ImageService Images = new(Path.Combine(AppPaths.Cache, "mobile-thumbs"), 1);
    private readonly Image image = new() { Stretch = Stretch.Uniform };
    private CancellationTokenSource? request;
    private Bitmap? bitmap;
    private bool attached;
    private MobileWorkspace? owner;
    private Photo? subscribedPhoto;
    private readonly Border frame = new() { BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent };
    private readonly TextBlock best = new() { Name = "BestChoiceBadge", Text = "★ Best", FontSize = 10, Foreground = Brushes.White, Background = Brushes.DarkGreen, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };
    private readonly TextBlock duplicate = new() { Name = "DuplicateBadge", Text = "Duplicate", FontSize = 10, Foreground = Brushes.White, Background = Brushes.SaddleBrown, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };
    private readonly TextBlock keep = new() { Name = "KeepBadge", Text = "✓", FontSize = 14, Foreground = Brushes.Black, Background = Brushes.BurlyWood, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Right, IsVisible = false };
    private readonly TextBlock viewing = new() { Name = "ViewingBadge", Text = "Viewing", FontSize = 10, Foreground = Brushes.White, Background = Brushes.RoyalBlue, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, IsVisible = false };
    public MobileTile()
    {
        var overlay = new Grid(); overlay.Children.Add(image); overlay.Children.Add(best); overlay.Children.Add(duplicate); overlay.Children.Add(keep); overlay.Children.Add(viewing); frame.Child = overlay; Content = frame;
        AttachedToVisualTree += (_, _) => { attached = true; owner = this.FindAncestorOfType<MobileView>()?.DataContext as MobileWorkspace; if (owner is not null) { owner.ThumbnailMarkersChanged += UpdateMarkers; owner.ThumbnailsInvalidated += Load; owner.PropertyChanged += OwnerChanged; } SubscribePhoto(); UpdateMarkers(); Load(); };
        DetachedFromVisualTree += (_, _) => { attached = false; if (owner is not null) { owner.ThumbnailMarkersChanged -= UpdateMarkers; owner.ThumbnailsInvalidated -= Load; owner.PropertyChanged -= OwnerChanged; } owner = null; if (subscribedPhoto is not null) subscribedPhoto.PropertyChanged -= PhotoChanged; subscribedPhoto = null; Clear(); };
        DataContextChanged += (_, _) => { if (attached) { SubscribePhoto(); UpdateMarkers(); Load(); } };
    }
    private void SubscribePhoto() { if (subscribedPhoto is not null) subscribedPhoto.PropertyChanged -= PhotoChanged; subscribedPhoto = DataContext as Photo; if (subscribedPhoto is not null) subscribedPhoto.PropertyChanged += PhotoChanged; }
    private void PhotoChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(Photo.IsSelected)) UpdateMarkers(); }
    private void OwnerChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(MobileWorkspace.Current)) UpdateMarkers(); }
    private void UpdateMarkers()
    {
        best.IsVisible = DataContext is Photo p && owner?.IsBestChoice(p) == true;
        duplicate.IsVisible = DataContext is Photo q && owner?.IsDuplicate(q) == true;
        keep.IsVisible = DataContext is Photo selected && selected.IsSelected;
        viewing.IsVisible = DataContext is Photo current && ReferenceEquals(owner?.Current, current);
        frame.BorderBrush = viewing.IsVisible ? Brushes.DodgerBlue : keep.IsVisible ? Brushes.BurlyWood : best.IsVisible ? Brushes.SeaGreen : duplicate.IsVisible ? Brushes.Peru : Brushes.Transparent;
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
            if (photo.DriveId is not null && owner is null) return;
            var bytes = photo.DriveId is null ? await Images.ThumbnailAsync(photo, 240, ct) : await owner!.ThumbnailAsync(photo, ct);
            ct.ThrowIfCancellationRequested();
            using var stream = new MemoryStream(bytes); bitmap = new Bitmap(stream); image.Source = bitmap;
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or HttpRequestException or InvalidOperationException) { ToolTip.SetTip(this, "Preview unavailable: " + e.Message); }
    }
}
