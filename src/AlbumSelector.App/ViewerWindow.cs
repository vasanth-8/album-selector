using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlbumSelector.App;

public sealed class ViewerWindow : Window
{
    private readonly MainViewModel vm;
    private readonly Image image = new() { Stretch = Stretch.Uniform };
    private readonly ScrollViewer scroll = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    private double zoom = 1;
    private Point? drag;
    public ViewerWindow(MainViewModel model)
    {
        vm = model; DataContext = vm; Title = "Photo preview · Album Selector"; Width = 1160; Height = 820; Background = Brushes.Black;
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(12) };
        Button Button(string text, Action action) { var b = new Button { Content = text }; b.Click += (_, _) => action(); toolbar.Children.Add(b); return b; }
        Button("← Previous", () => vm.Navigate(-1)); Button("Next →", () => vm.Navigate(1));
        Button("Fit", () => { zoom = 1; Resize(); }); Button("+", () => { zoom = Math.Min(8, zoom * 1.3); Resize(); }); Button("−", () => { zoom = Math.Max(.2, zoom / 1.3); Resize(); });
        Button("Full screen", () => WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen);
        var selected = new CheckBox { Content = "Keep this photograph", Margin = new Thickness(20, 0) }; selected.Bind(CheckBox.IsCheckedProperty, new Binding("Current.IsSelected") { Mode = BindingMode.TwoWay }); toolbar.Children.Add(selected);
        grid.Children.Add(toolbar); scroll.Content = image; Grid.SetRow(scroll, 1); grid.Children.Add(scroll);
        var caption = new TextBlock { Margin = new Thickness(16), Foreground = Brushes.White }; caption.Bind(TextBlock.TextProperty, new Binding("Current.Name")); Grid.SetRow(caption, 2); grid.Children.Add(caption);
        Content = grid; image.Bind(Image.SourceProperty, new Binding("Preview")); vm.PreviewChanged += Resize; SizeChanged += (_, _) => Resize(); Closed += (_, _) => vm.PreviewChanged -= Resize;
        KeyDown += (_, e) =>
        {
            switch (e.Key) { case Key.Left: vm.Navigate(-1); break; case Key.Right: vm.Navigate(1); break; case Key.Space: vm.ToggleCurrent(); break; case Key.Escape: Close(); break; default: return; }
            e.Handled = true;
        };
        image.PointerWheelChanged += (_, e) => { zoom = Math.Clamp(zoom * (e.Delta.Y > 0 ? 1.15 : .87), .2, 8); Resize(); e.Handled = true; };
        image.PointerPressed += (_, e) => { drag = e.GetPosition(scroll); e.Pointer.Capture(image); };
        image.PointerMoved += (_, e) => { if (drag is { } start) { var p = e.GetPosition(scroll); scroll.Offset += new Vector(start.X - p.X, start.Y - p.Y); drag = p; } };
        image.PointerReleased += (_, e) => { drag = null; e.Pointer.Capture(null); };
        Opened += (_, _) => Resize();
    }
    private void Resize() { image.Width = Math.Max(100, (Bounds.Width - 30) * zoom); image.Height = Math.Max(100, (Bounds.Height - 140) * zoom); }
}
