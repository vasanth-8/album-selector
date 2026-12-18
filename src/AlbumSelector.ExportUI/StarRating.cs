using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlbumSelector.ExportUI;

public sealed class StarRating : StackPanel
{
    public static readonly StyledProperty<int> ValueProperty = AvaloniaProperty.Register<StarRating, int>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);
    public int Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, Math.Clamp(value, 0, 5)); }
    public StarRating()
    {
        Orientation = Orientation.Horizontal; Spacing = 2;
        for (int n = 1; n <= 5; n++)
        {
            int rating = n;
            var star = new Button { Name = "RatingStar" + n, Width = 32, Height = 36, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 24, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(star, $"{n} stars · click the same star again to clear"); Avalonia.Automation.AutomationProperties.SetName(star, $"Rate {n} stars; click again to clear");
            star.Click += (_, e) => { e.Handled = true; SetCurrentValue(ValueProperty, Value == rating ? 0 : rating); };
            Children.Add(star);
        }
        Update();
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) { base.OnPropertyChanged(change); if (change.Property == ValueProperty) Update(); }
    private void Update() { for (int i = 0; i < Children.Count; i++) if (Children[i] is Button star) { star.Content = i < Value ? "★" : "☆"; star.Foreground = i < Value ? Brushes.DarkGoldenrod : Brushes.Gray; } }
}
