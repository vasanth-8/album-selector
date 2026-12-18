using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.Platform;

namespace AlbumSelector.ExportUI;

/// <summary>Desktop windows fit the monitor work area using platform positioning units.</summary>
public class ScreenAwareWindow : Window
{
    public int PlacementAdjustmentCount { get; private set; }
    protected virtual bool ScrollWindowContent => true;
    protected virtual Screen? TargetScreen() => Screens.ScreenFromWindow(this) ?? (Owner is Window owner ? Screens.ScreenFromWindow(owner) : null) ?? Screens.Primary;
    private bool fitting;
    private bool initialized;
    private bool closed;
    private double originalMinWidth, originalMinHeight, originalMaxWidth, originalMaxHeight;
    private ScrollViewer? overflow;
    private Control? boundedContent;
    private bool boundContentHeight;
    private bool initialPlacementComplete;
    protected bool IsInitialPlacement => !initialPlacementComplete;
    private readonly DispatcherTimer placementTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool watchingScreens;

    public ScreenAwareWindow()
    {
        placementTimer.Tick += (_, _) =>
        {
            placementTimer.Stop();
            if (closed || !IsVisible) return;
            if (DesktopWindowGeometry.IsInteractiveMoveOrResize(this)) { placementTimer.Start(); return; }
            FitToScreen();
        };
        ScalingChanged += (_, _) => SchedulePlacement();
        PositionChanged += (_, _) => SchedulePlacement();
        SizeChanged += (_, _) =>
        {
            if (ScrollWindowContent && initialized) EnsureScrollable();
            SizeContent(); SchedulePlacement();
        };
    }

    private void SchedulePlacement()
    {
        if (closed || fitting || !IsVisible) return;
        placementTimer.Stop(); placementTimer.Start();
    }

    protected override void OnOpened(EventArgs e)
    {
        if (!watchingScreens) { Screens.Changed += ScreensChanged; watchingScreens = true; }
        FitToScreen();
        initialPlacementComplete = true;
        base.OnOpened(e);
        SchedulePlacement();
    }

    private void ScreensChanged(object? sender, EventArgs e)
    {
        SchedulePlacement();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        // Let the OS own maximize/fullscreen tracking sizes, including during mixed-DPI moves.
        if (change.Property == WindowStateProperty && initialized && !closed && WindowState != WindowState.Normal)
        {
            MaxWidth = originalMaxWidth; MaxHeight = originalMaxHeight;
            MinWidth = 0; MinHeight = 0;
        }
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty && WindowState == WindowState.Normal && IsVisible && !closed)
            SchedulePlacement();
    }

    private void FitToScreen()
    {
        if (closed || WindowState == WindowState.Minimized || WindowState == WindowState.FullScreen) return;
        var screen = TargetScreen();
        if (screen is null) return;
        if (WindowState == WindowState.Maximized)
        {
            fitting = true;
            try { if (DesktopWindowGeometry.CorrectMaximizedFrame(this, screen.WorkingArea)) PlacementAdjustmentCount++; }
            finally { fitting = false; }
            return;
        }
        if (screen is not null) FitToWorkingArea(screen.WorkingArea, DesktopScaling);
    }

    /// <summary>Fits to the platform desktop work area, excluding taskbars/docks. Scaling is desktop units per logical unit.</summary>
    public void FitToWorkingArea(PixelRect workingArea, double scaling)
    {
        if (fitting || WindowState != WindowState.Normal || workingArea.Width <= 0 || workingArea.Height <= 0 || !double.IsFinite(scaling) || scaling <= 0) return;
        fitting = true;
        try
        {
            var previousPosition = Position; double previousWidth = Width, previousHeight = Height;
            if (!initialized)
            {
                originalMinWidth = MinWidth; originalMinHeight = MinHeight;
                originalMaxWidth = MaxWidth; originalMaxHeight = MaxHeight; initialized = true;
            }
            var frame = FrameSize ?? ClientSize;
            double frameWidth = Math.Max(16, frame.Width - ClientSize.Width);
            double frameHeight = Math.Max(48, frame.Height - ClientSize.Height);
            var limit = ClientLimit(workingArea, scaling, new Size(frameWidth, frameHeight));
            double width = Math.Min(originalMaxWidth, limit.Width), height = Math.Min(originalMaxHeight, limit.Height);
            MinWidth = Math.Min(originalMinWidth, width); MinHeight = Math.Min(originalMinHeight, height);
            // One-shot restored sizing, not persistent native max-track constraints.
            MaxWidth = originalMaxWidth; MaxHeight = originalMaxHeight;
            double desiredWidth = Math.Min(double.IsFinite(Width) ? Width : ClientSize.Width, width);
            double desiredHeight = Math.Min(double.IsFinite(Height) ? Height : ClientSize.Height, height);
            if (!double.IsFinite(Width) || Math.Abs(Width - desiredWidth) > .5) Width = desiredWidth;
            if (!double.IsFinite(Height) || Math.Abs(Height - desiredHeight) > .5) Height = desiredHeight;
            if (ScrollWindowContent) { EnsureScrollable(); SizeContent(); }
            var desiredPosition = ClampPosition(workingArea, scaling, new Size(Width + frameWidth, Height + frameHeight), Position);
            if (Position != desiredPosition) Position = desiredPosition;
            if (previousPosition != Position || previousWidth != Width || previousHeight != Height) PlacementAdjustmentCount++;
        }
        finally { fitting = false; }
    }

    public static Size ClientLimit(PixelRect work, double scaling, Size decoration)
    {
        double margin = Math.Min(12, Math.Min(work.Width, work.Height) / scaling / 8);
        return new Size(Math.Max(1, Math.Floor(work.Width / scaling - decoration.Width - margin * 2)), Math.Max(1, Math.Floor(work.Height / scaling - decoration.Height - margin * 2)));
    }

    public static PixelPoint ClampPosition(PixelRect work, double scaling, Size frame, PixelPoint position)
    {
        int margin = (int)Math.Min(12 * scaling, Math.Min(work.Width, work.Height) / 8d);
        int right = Math.Max(work.X + margin, work.Right - (int)Math.Ceiling(frame.Width * scaling) - margin);
        int bottom = Math.Max(work.Y + margin, work.Bottom - (int)Math.Ceiling(frame.Height * scaling) - margin);
        return new PixelPoint(Math.Clamp(position.X, work.X + margin, right), Math.Clamp(position.Y, work.Y + margin, bottom));
    }

    private void EnsureScrollable()
    {
        if (Content is ScrollViewer scroll)
        {
            scroll.AllowAutoHide = false;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            if (boundedContent is null && scroll.Content is Control form)
            {
                overflow = scroll; boundedContent = form;
            }
            return;
        }
        if (overflow is not null || Content is not Control content) return;
        // Keep complex preview grids bounded; an infinite ScrollViewer measure would break virtualization.
        boundedContent = content; boundContentHeight = content is not StackPanel; Content = null;
        overflow = new ScrollViewer { Content = content, AllowAutoHide = false, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Content = overflow;
    }

    private void SizeContent()
    {
        if (overflow is null || boundedContent is null) return;
        // Reserve the Fluent scrollbar gutter without feeding viewport changes back into layout.
        // That feedback can oscillate as automatic scrollbars appear/disappear on resize.
        double availableWidth = Math.Max(1, (ClientSize.Width > 0 ? ClientSize.Width : Width) - 16);
        double availableHeight = Math.Max(1, (ClientSize.Height > 0 ? ClientSize.Height : Height) - 16);
        boundedContent.Width = Math.Max(1, Math.Max(originalMinWidth, availableWidth) - boundedContent.Margin.Left - boundedContent.Margin.Right);
        if (boundContentHeight)
            boundedContent.Height = Math.Max(1, Math.Max(originalMinHeight, availableHeight) - boundedContent.Margin.Top - boundedContent.Margin.Bottom);
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true; placementTimer.Stop();
        if (watchingScreens) { Screens.Changed -= ScreensChanged; watchingScreens = false; }
        base.OnClosed(e);
    }
}
