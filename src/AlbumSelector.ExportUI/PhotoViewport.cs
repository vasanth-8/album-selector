using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.GestureRecognizers;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AlbumSelector.ExportUI;

public sealed class PhotoViewport : UserControl
{
    public static readonly StyledProperty<IImage?> SourceProperty = AvaloniaProperty.Register<PhotoViewport, IImage?>(nameof(Source));
    public IImage? Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public Image Image { get; } = new() { Name = "PreviewImage", Stretch = Stretch.Uniform, Focusable = true, FocusAdorner = null, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    public ScrollViewer Scroll { get; } = new() { Name = "PhotoScroll", HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly Grid surface = new();
    public double Zoom { get; private set; } = 1;
    public event Action? ZoomChanged;
    public void EnableSwipeNavigation(Action<int> navigate)
    {
        var swipe = new SwipeGestureRecognizer { CanHorizontallySwipe = Zoom <= 1 };
        GestureRecognizers.Add(swipe);
        ZoomChanged += () => swipe.CanHorizontallySwipe = Zoom <= 1;
        // Gesture velocity follows scrolling, opposite to the finger's travel.
        SwipeGestureEnded += (_, e) => { if (Zoom <= 1 && e.Velocity.X != 0) { navigate(e.Velocity.X > 0 ? 1 : -1); e.Handled = true; } };
    }
    private Point? drag;
    private double? pinchStart;
    public PhotoViewport()
    {
        surface.Children.Add(Image); Scroll.Content = surface; Content = Scroll;
        PropertyChanged += (_, e) => { if (e.Property == SourceProperty) { Image.Source = Source; Resize(); } };
        Scroll.SizeChanged += (_, _) => Resize();
        Scroll.AddHandler(PointerWheelChangedEvent, (_, e) => { ZoomAt(Zoom * Math.Pow(1.15, e.Delta.Y), e.GetPosition(Scroll)); e.Handled = true; }, RoutingStrategies.Tunnel);
        Scroll.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (e.Pointer.Type != PointerType.Mouse || !e.GetCurrentPoint(Scroll).Properties.IsLeftButtonPressed || Zoom <= 1 || IsScrollbar(e.Source)) return;
            Image.Focus(); drag = e.GetPosition(Scroll); e.Pointer.Capture(Scroll); e.Handled = true;
        }, RoutingStrategies.Tunnel);
        Scroll.AddHandler(PointerMovedEvent, (_, e) => { if (drag is { } start) { var point = e.GetPosition(Scroll); Scroll.Offset += start - point; drag = point; e.Handled = true; } }, RoutingStrategies.Tunnel);
        Scroll.AddHandler(PointerReleasedEvent, (_, e) => { if (drag is null) return; drag = null; e.Pointer.Capture(null); e.Handled = true; }, RoutingStrategies.Tunnel);
        Scroll.PointerCaptureLost += (_, _) => drag = null;
        GestureRecognizers.Add(new PinchGestureRecognizer());
        Pinch += (_, e) => { pinchStart ??= Zoom; ZoomAt(pinchStart.Value * e.Scale, e.ScaleOrigin); e.Handled = true; };
        PinchEnded += (_, _) => pinchStart = null;
        DoubleTapped += (_, _) => Fit();
    }
    private static bool IsScrollbar(object? source) => source is Control control && (control is ScrollBar || control.FindAncestorOfType<ScrollBar>() is not null);
    public void ZoomAt(double value, Point point)
    {
        var anchor = Scroll.TranslatePoint(point, Image) ?? default;
        double x = anchor.X / Math.Max(1, Image.Bounds.Width), y = anchor.Y / Math.Max(1, Image.Bounds.Height);
        Zoom = Math.Clamp(value, 1, 8); Resize();
        for (int pass = 0; pass < 3; pass++)
        {
            Scroll.UpdateLayout();
            if (Image.TranslatePoint(new Point(x * Image.Bounds.Width, y * Image.Bounds.Height), Scroll) is { } target) Scroll.Offset += target - point;
        }
        ZoomChanged?.Invoke();
    }
    public void Fit() { Zoom = 1; Scroll.Offset = default; Resize(); ZoomChanged?.Invoke(); }
    public void Resize()
    {
        Image.Width = Math.Max(1, Scroll.Bounds.Width - 24) * Zoom; Image.Height = Math.Max(1, Scroll.Bounds.Height - 24) * Zoom;
        surface.Width = Image.Width; surface.Height = Image.Height;
        Scroll.Cursor = new Cursor(Zoom > 1 ? StandardCursorType.SizeAll : StandardCursorType.Arrow);
    }
}
