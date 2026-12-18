using AlbumSelector.ExportUI;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Xunit;

namespace AlbumSelector.Tests;

public class MaximizeWindowTests
{
    [AvaloniaTheory]
    [InlineData(WindowState.Maximized)]
    [InlineData(WindowState.FullScreen)]
    public async Task MonitorFittingDoesNotInstallNativeMaximumTrackLimits(WindowState state)
    {
        var window = new ScreenAwareWindow { Width = 1100, Height = 800, MinWidth = 500, MinHeight = 400, Content = new TextBlock { Text = "Resize regression" } };
        try
        {
            window.Show(); await Task.Delay(30, TestContext.Current.CancellationToken);
            Assert.Equal(double.PositiveInfinity, window.MaxWidth); Assert.Equal(double.PositiveInfinity, window.MaxHeight);
            window.WindowState = state;
            Assert.Equal(double.PositiveInfinity, window.MaxWidth); Assert.Equal(double.PositiveInfinity, window.MaxHeight);
            window.FitToWorkingArea(new PixelRect(0, 0, 1024, 720), 2);
            Assert.Equal(double.PositiveInfinity, window.MaxWidth); Assert.Equal(double.PositiveInfinity, window.MaxHeight);
            window.WindowState = WindowState.Normal; await Task.Delay(350, TestContext.Current.CancellationToken); window.UpdateLayout();
            Assert.Equal(double.PositiveInfinity, window.MaxWidth); Assert.Equal(double.PositiveInfinity, window.MaxHeight);
            Assert.True(window.Width <= window.MaxWidth && window.Height <= window.MaxHeight);
        }
        finally { window.Close(); }
    }

    [Fact]
    public void ContainmentAloneDoesNotProveMaximizedWindowFillsWorkingArea()
    {
        var area = new PixelRect(0, 0, 1920, 1128);
        var tooSmall = new PixelRect(0, 0, 1860, 1054);
        Assert.True(DesktopWindowGeometry.IsContained(area, tooSmall));
        Assert.False(DesktopWindowGeometry.FillsArea(area, tooSmall));
        Assert.True(DesktopWindowGeometry.FillsArea(area, area));
    }
}
