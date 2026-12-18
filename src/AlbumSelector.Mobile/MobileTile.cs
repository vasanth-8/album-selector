using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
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
    private readonly TextBlock best = new() { Name = "BestChoiceBadge", Text = "★", FontSize = 10, Foreground = Brushes.White, Background = Brushes.DarkGreen, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };
    private readonly TextBlock keep = new() { Name = "KeepBadge", Text = "✓", FontSize = 14, Foreground = Brushes.Black, Background = Brushes.BurlyWood, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Right, IsVisible = false };
    private readonly TextBlock viewing = new() { Name = "ViewingBadge", Text = "Viewing", FontSize = 10, Foreground = Brushes.White, Background = Brushes.RoyalBlue, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, IsVisible = false };
    public MobileTile()
    {
        ToolTip.SetTip(best, "Best choice in its similar-photo group, or your manual preferred photograph");
        Avalonia.Automation.AutomationProperties.SetName(best, "Best choice");
        var overlay = new Grid(); overlay.Children.Add(image); overlay.Children.Add(best); overlay.Children.Add(keep); overlay.Children.Add(viewing); frame.Child = overlay; Content = frame;
        var favourite = new AlbumSelector.ExportUI.FavouriteButton { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        favourite.Bind(ToggleButton.IsCheckedProperty, new Binding("IsFavourite") { Mode = BindingMode.TwoWay }); overlay.Children.Add(favourite);
        keep.VerticalAlignment = VerticalAlignment.Bottom; best.Text = "★";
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
        if (DataContext is Photo explained) ToolTip.SetTip(best, ThumbnailStatus.Explanation(explained));
        keep.IsVisible = DataContext is Photo selected && selected.IsSelected;
        viewing.Margin = new Thickness(0, 0, keep.IsVisible ? 18 : 0, 0);
        viewing.IsVisible = DataContext is Photo current && ReferenceEquals(owner?.Current, current);
        frame.BorderBrush = viewing.IsVisible ? Brushes.DodgerBlue : keep.IsVisible ? Brushes.BurlyWood : best.IsVisible ? Brushes.SeaGreen : Brushes.Transparent;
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
            using var stream = new MemoryStream(bytes); bitmap = new Bitmap(stream); image.Source = bitmap; ToolTip.SetTip(this, null);
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or HttpRequestException or InvalidOperationException)
        { if (!ct.IsCancellationRequested && ReferenceEquals(DataContext, photo)) ToolTip.SetTip(this, "Preview unavailable: " + e.Message); }
    }
}
