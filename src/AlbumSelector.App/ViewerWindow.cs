using AlbumSelector.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using System.ComponentModel;

namespace AlbumSelector.App;

public sealed class ViewerWindow : Window
{
    private readonly MainViewModel vm;
    private readonly Image image = new() { Name = "PreviewImage", Stretch = Stretch.Uniform, Focusable = true, FocusAdorner = null, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly ScrollViewer scroll = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    private readonly ListBox filmstrip;
    private readonly TextBlock position = new() { Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0) };
    private readonly CheckBox selected;
    private readonly Button previous, next;
    private Photo? displayed;
    private bool synchronizing;
    private double zoom = 1;
    private Point? drag;

    public ViewerWindow(MainViewModel model)
    {
        vm = model; DataContext = vm; Title = "Photo preview · Album Selector";
        Width = 1160; Height = 820; MinWidth = 760; MinHeight = 560;
        Background = Brushes.Black; Foreground = Brushes.White; RequestedThemeVariant = ThemeVariant.Dark;
        var grid = new Grid { RowDefinitions = new("Auto,*,Auto,118") };
        var toolbar = new WrapPanel { Orientation = Orientation.Horizontal };
        Button ActionButton(string name, string text, Action action)
        {
            var button = new Button { Name = name, Content = text, MinHeight = 40, Margin = new Thickness(0, 3, 8, 3) };
            button.Click += (_, _) => { action(); image.Focus(); }; toolbar.Children.Add(button); return button;
        }
        previous = ActionButton("PreviousPhoto", "← Previous", () => vm.Navigate(-1));
        next = ActionButton("NextPhoto", "Next →", () => vm.Navigate(1));
        ActionButton("FitPhoto", "Fit", Fit);
        ActionButton("ZoomOut", "−", () => { zoom = Math.Max(.2, zoom / 1.3); Resize(); });
        ActionButton("ZoomIn", "+", () => { zoom = Math.Min(8, zoom * 1.3); Resize(); });
        ActionButton("ToggleFullscreen", "Full screen", ToggleFullscreen);
        selected = new() { Name = "KeepPreviewPhoto", Content = "Keep this photograph", Margin = new Thickness(10, 3, 12, 3), MinHeight = 40, Foreground = Brushes.White };
        selected.Bind(CheckBox.IsCheckedProperty, new Binding("Current.IsSelected") { Mode = BindingMode.TwoWay });
        toolbar.Children.Add(selected); toolbar.Children.Add(position);
        grid.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#1A232E")), Padding = new Thickness(12, 5), Child = toolbar });
        scroll.Content = image; Grid.SetRow(scroll, 1); grid.Children.Add(scroll);
        var caption = new TextBlock { Name = "PreviewCaption", Margin = new Thickness(16, 7), Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis };
        caption.Bind(TextBlock.TextProperty, new Binding("Current.Name"));
        var previewStatus = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.Parse("#A8B2BE")),
            FontSize = 11,
            MaxWidth = 380,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 16, 0)
        };
        previewStatus.Bind(TextBlock.TextProperty, new Binding("PreviewStatus")); previewStatus.Bind(ToolTip.TipProperty, new Binding("PreviewStatus"));
        var details = new Grid { ColumnDefinitions = new("*,Auto") }; details.Children.Add(caption); Grid.SetColumn(previewStatus, 1); details.Children.Add(previewStatus);
        Grid.SetRow(details, 2); grid.Children.Add(details);
        filmstrip = new ListBox
        {
            Name = "PreviewFilmstrip",
            ItemsSource = vm.Visible,
            Background = new SolidColorBrush(Color.Parse("#141B24")),
            SelectionMode = SelectionMode.Single,
            BorderThickness = new Thickness(0),
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel { Orientation = Orientation.Horizontal }),
            ItemTemplate = new FuncDataTemplate<Photo>((_, _) => new FilmstripTile(vm))
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(filmstrip, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(filmstrip, Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled);
        filmstrip.SelectionChanged += (_, _) =>
        { if (!synchronizing && !vm.IsRefreshingView && filmstrip.SelectedItem is Photo photo) vm.Current = photo; };
        Grid.SetRow(filmstrip, 3); grid.Children.Add(filmstrip);
        Content = grid; image.Bind(Image.SourceProperty, new Binding("Preview"));
        vm.PreviewChanged += Resize; vm.PropertyChanged += ModelChanged; vm.ViewRefreshed += RefreshNavigation;
        scroll.SizeChanged += (_, _) => Resize();
        Closed += (_, _) => { vm.PreviewChanged -= Resize; vm.PropertyChanged -= ModelChanged; vm.ViewRefreshed -= RefreshNavigation; };
        // Tunnel before ListBox, ScrollViewer or button focus navigation can consume Left/Right/Space.
        AddHandler(KeyDownEvent, HandleKey, RoutingStrategies.Tunnel);
        image.PointerWheelChanged += (_, e) => { zoom = Math.Clamp(zoom * (e.Delta.Y > 0 ? 1.15 : .87), .2, 8); Resize(); e.Handled = true; };
        image.PointerPressed += (_, e) => { image.Focus(); drag = e.GetPosition(scroll); e.Pointer.Capture(image); };
        image.PointerMoved += (_, e) => { if (drag is { } start) { var point = e.GetPosition(scroll); scroll.Offset += new Vector(start.X - point.X, start.Y - point.Y); drag = point; } };
        image.PointerReleased += (_, e) => { drag = null; e.Pointer.Capture(null); };
        image.DoubleTapped += (_, _) => Fit();
        Opened += (_, _) => { RefreshNavigation(); Resize(); image.Focus(); };
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left: vm.Navigate(-1); image.Focus(); break;
            case Key.Right: vm.Navigate(1); image.Focus(); break;
            case Key.Home: if (vm.Visible.Count > 0) vm.Current = vm.Visible[0]; image.Focus(); break;
            case Key.End: if (vm.Visible.Count > 0) vm.Current = vm.Visible[^1]; image.Focus(); break;
            case Key.Space: vm.ToggleCurrent(); break;
            case Key.Escape: Close(); break;
            case Key.F11: ToggleFullscreen(); break;
            default: return;
        }
        e.Handled = true;
    }
    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    { if (e.PropertyName == nameof(MainViewModel.Current) && !vm.IsRefreshingView) RefreshNavigation(); }
    private void RefreshNavigation()
    {
        if (vm.Current is null && vm.Visible.Count > 0) { vm.Current = vm.Visible[0]; return; }
        if (!ReferenceEquals(displayed, vm.Current)) { displayed = vm.Current; Fit(); }
        int index = vm.Current is null ? -1 : vm.Visible.IndexOf(vm.Current);
        previous.IsEnabled = index > 0; next.IsEnabled = index >= 0 && index < vm.Visible.Count - 1;
        selected.IsEnabled = vm.Current is not null;
        position.Text = index < 0 ? "No photographs in this view" : $"{index + 1:N0} / {vm.Visible.Count:N0}";
        synchronizing = true;
        try { filmstrip.SelectedItem = index < 0 ? null : vm.Current; if (index >= 0) filmstrip.ScrollIntoView(vm.Current!); }
        finally { synchronizing = false; }
    }
    private void ToggleFullscreen() => WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
    private void Fit() { zoom = 1; scroll.Offset = default; Resize(); }
    private void Resize()
    {
        image.Width = Math.Max(1, scroll.Bounds.Width - 24) * zoom;
        image.Height = Math.Max(1, scroll.Bounds.Height - 24) * zoom;
    }
}
