using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace AlbumSelector.Mobile;

public sealed class MobileTile : UserControl
{
    private static readonly ImageService Images = new(Path.Combine(AppPaths.Cache, "mobile-thumbs"), 1);
    private readonly Image image = new() { Stretch = Stretch.Uniform };
    private CancellationTokenSource? request;
    private Bitmap? bitmap;
    private bool attached;
    public MobileTile()
    {
        Content = image;
        AttachedToVisualTree += (_, _) => { attached = true; Load(); };
        DetachedFromVisualTree += (_, _) => { attached = false; Clear(); };
        DataContextChanged += (_, _) => { if (attached) Load(); };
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
