using AlbumSelector.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace AlbumSelector.ExportUI;

public static class FilmstripInput
{
    public static void Attach(ListBox strip, Action<Photo> select, Func<bool> refreshing)
    {
        // Keep a horizontal thumbnail reveal inside the strip instead of scrolling its parent details pane.
        strip.AddHandler(Control.RequestBringIntoViewEvent, (_, e) => e.Handled = true, RoutingStrategies.Bubble);
        Point? start = null; Vector offset = default; bool dragging = false; Photo? photo = null;
        ScrollViewer? Scroll() => strip.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        strip.AddHandler(InputElement.PointerWheelChangedEvent, (_, e) => { if (Scroll() is not { } scroll) return; scroll.Offset = new Vector(scroll.Offset.X - (e.Delta.X != 0 ? e.Delta.X : e.Delta.Y) * 100, 0); e.Handled = true; }, RoutingStrategies.Tunnel);
        strip.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(strip).Properties.IsLeftButtonPressed || Scroll() is not { } scroll) return;
            if (e.Source is Control control && (control is ScrollBar || control.FindAncestorOfType<ScrollBar>() is not null)) return;
            start = e.GetPosition(strip); offset = scroll.Offset; dragging = false; photo = (e.Source as Control)?.DataContext as Photo; e.Pointer.Capture(strip); e.Handled = true;
        }, RoutingStrategies.Tunnel);
        strip.AddHandler(InputElement.PointerMovedEvent, (_, e) =>
        {
            if (start is not { } point || Scroll() is not { } scroll) return;
            double delta = e.GetPosition(strip).X - point.X; if (Math.Abs(delta) > 6) dragging = true;
            if (dragging) scroll.Offset = new Vector(offset.X - delta, 0); e.Handled = true;
        }, RoutingStrategies.Tunnel);
        strip.AddHandler(InputElement.PointerReleasedEvent, (_, e) =>
        {
            if (start is null) return;
            if (!dragging && !refreshing() && photo is not null && strip.ItemsSource is IEnumerable<Photo> items && items.Contains(photo)) select(photo);
            start = null; photo = null; e.Pointer.Capture(null); e.Handled = true;
        }, RoutingStrategies.Tunnel);
        strip.PointerCaptureLost += (_, _) => { start = null; photo = null; };
    }
}
