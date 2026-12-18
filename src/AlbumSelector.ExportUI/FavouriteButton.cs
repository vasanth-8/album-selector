using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlbumSelector.ExportUI;

public sealed class FavouriteButton : ToggleButton
{
    private readonly Avalonia.Controls.Shapes.Path heart;
    public FavouriteButton()
    {
        Name = "ThumbnailFavourite"; Width = Height = 28; MinWidth = MinHeight = 0; Padding = new Thickness(0);
        HorizontalContentAlignment = HorizontalAlignment.Center; VerticalContentAlignment = VerticalAlignment.Center;
        Background = new SolidColorBrush(Color.FromArgb(175, 0, 0, 0)); BorderThickness = new Thickness(0); CornerRadius = new CornerRadius(14);
        heart = new() { Data = Geometry.Parse("M10,4 C8,0 0,0 0,6 C0,11 10,17 10,17 C10,17 20,11 20,6 C20,0 12,0 10,4 Z"), Width = 15, Height = 14, Stretch = Stretch.Uniform, Stroke = Brushes.White, StrokeThickness = 1.5 };
        Content = heart; Update(); Avalonia.Automation.AutomationProperties.SetName(this, "Toggle favourite");
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) { base.OnPropertyChanged(change); if (change.Property == IsCheckedProperty) Update(); }
    private void Update() { if (heart is null) return; heart.Fill = IsChecked == true ? Brushes.IndianRed : Brushes.Transparent; ToolTip.SetTip(this, IsChecked == true ? "Remove favourite" : "Mark as favourite"); }
}
