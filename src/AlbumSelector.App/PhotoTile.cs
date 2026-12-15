using AlbumSelector.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using System.ComponentModel;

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
    private readonly Border currentFrame;
    private readonly TextBlock viewing;
    private readonly TextBlock bestChoice;
    private readonly TextBlock duplicate;
    private readonly Border bestFrame;
    public bool IsCurrentPhoto { get; private set; }
    public PhotoTile()
    {
        MinWidth = 80; Margin = new Thickness(5); Focusable = true;
        var preview = new Grid(); preview.Children.Add(error); preview.Children.Add(image);
        viewing = new TextBlock
        {
            Text = "Viewing",
            FontSize = 10,
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.Parse("#215C99")),
            Padding = new Thickness(5, 2),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(6),
            IsVisible = false
        };
        preview.Children.Add(viewing);
        bestChoice = new TextBlock
        {
            Name = "BestChoiceBadge",
            Text = "★ Best choice",
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.Parse("#236747")),
            Padding = new Thickness(6, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(6),
            IsVisible = false
        };
        preview.Children.Add(bestChoice);
        duplicate = new TextBlock
        {
            Name = "DuplicateBadge",
            Text = "Duplicate",
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.Parse("#8B411C")),
            Padding = new Thickness(6, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(6),
            IsVisible = false
        };
        ToolTip.SetTip(duplicate, "An identical copy of this photograph exists in this project. Originals are unchanged.");
        preview.Children.Add(duplicate);
        bestFrame = new Border { Name = "BestChoiceFrame", BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Child = preview };
        var stack = new StackPanel(); stack.Children.Add(bestFrame); stack.Children.Add(check); stack.Children.Add(name);
        var border = new Border { CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), Padding = new Thickness(3), Child = stack };
        border.Bind(Border.BackgroundProperty, this.GetResourceObservable("TileBackground"));
        border.Bind(Border.BorderBrushProperty, new Binding("IsSelected") { Converter = SelectedBrushConverter.Instance });
        currentFrame = new Border { Name = "CurrentPhotoFrame", CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Child = border };
        Content = currentFrame;
        check.Bind(CheckBox.IsCheckedProperty, new Binding("IsSelected") { Mode = BindingMode.TwoWay });
        name.Bind(TextBlock.TextProperty, new Binding("Name"));
        ToolTip.SetTip(this, "Space to select · Double-click to preview");
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && DataContext is Photo p && this.FindAncestorOfType<MainWindow>() is { } window)
            {
                window.ViewModel.Current = p;
                bool checkbox = e.Source is Control control && (control is CheckBox || control.FindAncestorOfType<CheckBox>() is not null);
                if (e.ClickCount == 2 && !checkbox) window.OpenViewer();
            }
        }, RoutingStrategies.Tunnel);
        GotFocus += (_, e) => { if (e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional && owner is not null && DataContext is Photo photo) owner.Current = photo; };
        DataContextChanged += (_, _) => { UpdateCurrent(); UpdateBestChoice(); if (TopLevel.GetTopLevel(this) is not null) Load(); };
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    { base.OnAttachedToVisualTree(e); owner = this.FindAncestorOfType<MainWindow>()?.ViewModel; if (owner is not null) { owner.ThumbnailsInvalidated += Load; owner.PropertyChanged += OwnerChanged; owner.ViewRefreshed += UpdateBestChoice; } UpdateCurrent(); UpdateBestChoice(); Load(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    { if (owner is not null) { owner.ThumbnailsInvalidated -= Load; owner.PropertyChanged -= OwnerChanged; owner.ViewRefreshed -= UpdateBestChoice; } owner = null; Release(); base.OnDetachedFromVisualTree(e); }
    private void UpdateBestChoice()
    {
        bool recommended = DataContext is Photo photo && owner?.IsBestChoice(photo) == true;
        bestChoice.IsVisible = recommended;
        bool duplicated = DataContext is Photo candidate && owner?.IsDuplicate(candidate) == true;
        duplicate.IsVisible = duplicated;
        bestFrame.BorderBrush = recommended ? new SolidColorBrush(Color.Parse("#51BB87")) : duplicated ? new SolidColorBrush(Color.Parse("#DC854C")) : Brushes.Transparent;
        if (DataContext is Photo p)
        {
            ToolTip.SetTip(this, $"{p.SourceName} / {p.RelativePath}\nSpace to select · Double-click to preview");
            ToolTip.SetTip(bestChoice, (p.BestShotOverride ? "Your preferred photograph" : "Highest-ranked photograph in this similar-photo group") + $" · {p.Quality:0.#}/100\n" + p.AnalysisReason);
        }
    }
    private void OwnerChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(MainViewModel.Current)) UpdateCurrent(); }
    private void UpdateCurrent()
    {
        IsCurrentPhoto = owner?.Current is { } current && ReferenceEquals(DataContext, current);
        currentFrame.BorderBrush = IsCurrentPhoto ? new SolidColorBrush(Color.Parse("#6AAFFF")) : Brushes.Transparent;
        viewing.IsVisible = IsCurrentPhoto;
    }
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
