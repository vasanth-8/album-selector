using AlbumSelector.Core;
using AlbumSelector.ExportUI;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using System.ComponentModel;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace AlbumSelector.Mobile;

public sealed class MobilePreview : UserControl, IDisposable
{
    private readonly MobileWorkspace vm;
    private readonly PhotoViewport viewport = new();
    private readonly ListBox strip;
    private Photo? displayed;
    private bool syncing;
    public MobilePreview(MobileWorkspace workspace, Action close)
    {
        vm = workspace; DataContext = vm;
        var root = new Grid { RowDefinitions = new("Auto,*,Auto,100"), Background = Brushes.Black };
        var toolbar = new Grid { Name = "PreviewToolbar", ColumnDefinitions = new("*,*,*"), RowDefinitions = new("Auto,Auto,Auto") };
        void Button(string label, int row, int column, Action action)
        {
            var button = new Button { Content = label, Height = 40, MinHeight = 40, Padding = new Thickness(6, 4), FontSize = 12, Margin = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Background = new SolidColorBrush(Color.Parse("#46505B")), Foreground = Brushes.White };
            button.Click += (_, _) => { action(); viewport.Image.Focus(); }; Grid.SetRow(button, row); Grid.SetColumn(button, column); toolbar.Children.Add(button);
        }
        Button("← Previous", 0, 0, () => vm.Navigate(-1)); Button("Fit", 0, 1, viewport.Fit); Button("Next →", 0, 2, () => vm.Navigate(1));
        Button("− Zoom", 1, 0, () => viewport.ZoomAt(viewport.Zoom / 1.3, new Point(viewport.Scroll.Bounds.Width / 2, viewport.Scroll.Bounds.Height / 2)));
        Button("Close", 1, 1, close);
        Button("+ Zoom", 1, 2, () => viewport.ZoomAt(viewport.Zoom * 1.3, new Point(viewport.Scroll.Bounds.Width / 2, viewport.Scroll.Bounds.Height / 2)));
        var keep = new CheckBox { Content = "Keep this photograph", Foreground = Brushes.White, MinHeight = 40, Margin = new Thickness(4, 0) }; keep.Bind(CheckBox.IsCheckedProperty, new Binding("Current.IsSelected") { Mode = BindingMode.TwoWay }); Grid.SetRow(keep, 2); Grid.SetColumnSpan(keep, 3); toolbar.Children.Add(keep);
        root.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#1A232E")), Child = toolbar }); viewport.Bind(PhotoViewport.SourceProperty, new Binding("Preview")); Grid.SetRow(viewport, 1); root.Children.Add(viewport);
        viewport.EnableSwipeNavigation(vm.Navigate);
        var caption = new StackPanel();
        var name = new TextBlock { Foreground = Brushes.White }; name.Bind(TextBlock.TextProperty, new Binding("Current.Name")); caption.Children.Add(name);
        var summary = new TextBlock { Foreground = Brushes.White, FontSize = 11 }; summary.Bind(TextBlock.TextProperty, new Binding("PreviewSummary")); caption.Children.Add(summary); Grid.SetRow(caption, 2); root.Children.Add(caption);
        var hint = new TextBlock { Text = "Swipe left/right for next/previous · Pinch to zoom", Foreground = Brushes.LightGray, FontSize = 10, TextWrapping = TextWrapping.Wrap };
        caption.Children.Add(hint); viewport.ZoomChanged += () => hint.Text = viewport.Zoom > 1 ? "Drag to pan · Fit to swipe between photographs" : "Swipe left/right for next/previous · Pinch to zoom";
        strip = new ListBox { Name = "LargePreviewFilmstrip", ItemsSource = vm.Visible, Background = Brushes.Black, ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel { Orientation = Orientation.Horizontal }), ItemTemplate = new FuncDataTemplate<Photo>((_, _) => new MobileTile { Width = 96, Height = 80 }) };
        ScrollViewer.SetHorizontalScrollBarVisibility(strip, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto); ScrollViewer.SetVerticalScrollBarVisibility(strip, Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled);
        strip.SelectionChanged += (_, _) => { if (!syncing && !vm.IsRefreshingView && strip.SelectedItem is Photo photo) vm.Current = photo; };
        FilmstripInput.Attach(strip, photo => vm.Current = photo, () => vm.IsRefreshingView);
        Grid.SetRow(strip, 3); root.Children.Add(strip); Content = root;
        vm.PropertyChanged += Changed; vm.ViewRefreshed += Sync; AttachedToVisualTree += (_, _) => { Sync(); viewport.Image.Focus(); };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Left: vm.Navigate(-1); break;
                case Key.Right: vm.Navigate(1); break;
                case Key.Home: if (vm.Visible.Count > 0) vm.Current = vm.Visible[0]; break;
                case Key.End: if (vm.Visible.Count > 0) vm.Current = vm.Visible[^1]; break;
                case Key.Space: if (vm.Current is not null) vm.Current.IsSelected = !vm.Current.IsSelected; break;
                case Key.Escape: close(); break;
                default: return;
            }
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
    }
    private void Changed(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(MobileWorkspace.Current)) Sync(); }
    private void Sync()
    {
        if (!ReferenceEquals(displayed, vm.Current)) { displayed = vm.Current; viewport.Fit(); }
        if (ReferenceEquals(strip.SelectedItem, vm.Current)) return;
        syncing = true; try { strip.SelectedItem = vm.Current; if (vm.Current is not null) strip.ScrollIntoView(vm.Current); } finally { syncing = false; }
    }
    public void Dispose() { vm.PropertyChanged -= Changed; vm.ViewRefreshed -= Sync; }
}
