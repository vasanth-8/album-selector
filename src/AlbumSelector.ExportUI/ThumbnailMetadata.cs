using AlbumSelector.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using System.ComponentModel;

namespace AlbumSelector.ExportUI;

public sealed class TagClickedEventArgs(string tag) : EventArgs { public string Tag { get; } = tag; }

public sealed class ThumbnailMetadata : UserControl
{
    public static readonly StyledProperty<Photo?> PhotoProperty = AvaloniaProperty.Register<ThumbnailMetadata, Photo?>(nameof(Photo));
    public Photo? Photo { get => GetValue(PhotoProperty); set => SetValue(PhotoProperty, value); }
    public event EventHandler<TagClickedEventArgs>? TagClicked;
    private Photo? subscribed;
    private readonly TextBlock rating = new() { Name = "ThumbnailRating", FontSize = 11, Foreground = Brushes.DarkGoldenrod, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = 5 };
    public ThumbnailMetadata()
    {
        Height = 26; ClipToBounds = true; row.Children.Add(rating);
        Content = new ScrollViewer { Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, AllowAutoHide = false };
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) { base.OnPropertyChanged(change); if (change.Property == PhotoProperty) { Subscribe(); Update(); } }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Subscribe(); Update(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { if (subscribed is not null) subscribed.PropertyChanged -= Changed; subscribed = null; base.OnDetachedFromVisualTree(e); }
    private void Subscribe() { if (subscribed is not null) subscribed.PropertyChanged -= Changed; subscribed = Photo; if (subscribed is not null) subscribed.PropertyChanged += Changed; }
    private void Changed(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName is nameof(Core.Photo.Rating) or nameof(Core.Photo.Tags)) Update(); }
    private void Update()
    {
        if (rating is null) return;
        rating.Text = Photo is { Rating: > 0 } p ? new string('★', p.Rating) + $" {p.Rating}/5" : "";
        rating.IsVisible = !string.IsNullOrEmpty(rating.Text); ToolTip.SetTip(rating, Photo is null ? "" : $"Rating {Photo.Rating}/5");
        while (row.Children.Count > 1) row.Children.RemoveAt(row.Children.Count - 1);
        foreach (string tag in PhotoTags.Parse(Photo?.Tags))
        {
            var chip = new Button { Name = "TagChip", Tag = tag, Content = new TextBlock { Text = tag, FontSize = 10, MaxWidth = 110, TextTrimming = TextTrimming.CharacterEllipsis }, Height = 22, MinHeight = 0, MinWidth = 0, Padding = new Thickness(6, 2), CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.Parse(PhotoTags.Colour(tag))), Foreground = Brushes.White, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(chip, $"Filter by tag: {tag}");
            chip.Click += (_, e) => { e.Handled = true; TagClicked?.Invoke(this, new(tag)); }; row.Children.Add(chip);
        }
        IsVisible = rating.IsVisible || row.Children.Count > 1;
    }
}
