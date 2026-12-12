using AlbumSelector.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace AlbumSelector.App;

public sealed class PhotoTile : UserControl
{
    private readonly Image image = new() { Stretch = Stretch.Uniform, Height = 142, Margin = new Thickness(4) };
    private readonly TextBlock name = new() { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 0, 8, 8) };
    private readonly CheckBox check = new() { Content = "Keep", FontSize = 11, Margin = new Thickness(8, 0), MinHeight = 26 };
    private readonly TextBlock error = new() { Text = "Loading…", Opacity = .45, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private CancellationTokenSource? request;
    private Bitmap? bitmap;
    private MainViewModel? owner;
    public PhotoTile()
    {
        MinWidth = 80; Margin = new Thickness(5); Focusable = true;
        var preview = new Grid(); preview.Children.Add(error); preview.Children.Add(image);
        var stack = new StackPanel(); stack.Children.Add(preview); stack.Children.Add(check); stack.Children.Add(name);
        var border = new Border { CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), Padding = new Thickness(3), Child = stack };
        border.Bind(Border.BackgroundProperty, this.GetResourceObservable("TileBackground"));
        border.Bind(Border.BorderBrushProperty, new Binding("IsSelected") { Converter = SelectedBrushConverter.Instance });
        Content = border;
        check.Bind(CheckBox.IsCheckedProperty, new Binding("IsSelected") { Mode = BindingMode.TwoWay });
        name.Bind(TextBlock.TextProperty, new Binding("Name"));
        ToolTip.SetTip(this, "Space to select · Double-click to preview");
        PointerPressed += (_, e) =>
        {
            if (DataContext is Photo p && this.FindAncestorOfType<MainWindow>() is { } window)
            {
                window.ViewModel.Current = p;
                if (e.ClickCount == 2) window.OpenViewer();
            }
        };
        DataContextChanged += (_, _) => { if (TopLevel.GetTopLevel(this) is not null) Load(); };
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    { base.OnAttachedToVisualTree(e); owner = this.FindAncestorOfType<MainWindow>()?.ViewModel; if (owner is not null) owner.ThumbnailsInvalidated += Load; Load(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    { if (owner is not null) owner.ThumbnailsInvalidated -= Load; owner = null; Release(); base.OnDetachedFromVisualTree(e); }
    private void Release() { request?.Cancel(); request?.Dispose(); request = null; image.Source = null; bitmap?.Dispose(); bitmap = null; }
    private async void Load()
    {
        Release(); if (DataContext is not Photo photo || this.FindAncestorOfType<MainWindow>() is not { } window) return;
        request = new(); var ct = request.Token; error.Text = "Loading…";
        try
        {
            var bytes = photo.DriveId is null ? await window.ViewModel.Images.ThumbnailAsync(photo, 360, ct) : await window.ViewModel.Drive.ThumbnailAsync(photo, ct);
            ct.ThrowIfCancellationRequested(); bitmap = new Bitmap(new MemoryStream(bytes)); image.Source = bitmap; error.Text = "";
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (!ct.IsCancellationRequested) { error.Text = "Preview unavailable"; ToolTip.SetTip(this, e.Message); } }
    }
}

public sealed class SelectedBrushConverter : Avalonia.Data.Converters.IValueConverter
{
    public static SelectedBrushConverter Instance { get; } = new();
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        new SolidColorBrush(value is true ? Color.Parse("#DBB681") : Color.Parse("#35404B"));
    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}
