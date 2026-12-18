using AlbumSelector.ExportUI;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Xunit;

namespace AlbumSelector.Tests;

public class WindowTransferTests
{
    [AvaloniaFact]
    public async Task ContinuousMovementIsNotRepositionedUntilItSettles()
    {
        var window = new ScreenAwareWindow { Width = 600, Height = 400, Content = new TextBlock { Text = "Movement regression" } };
        try
        {
            window.Show(); await Task.Delay(400, TestContext.Current.CancellationToken);
            int before = window.PlacementAdjustmentCount;
            var screen = window.Screens.ScreenFromWindow(window)!;
            for (int i = 0; i < 12; i++)
            {
                window.Position = new PixelPoint(screen.WorkingArea.Right - 100 + i, screen.WorkingArea.Y + 40);
                await Task.Delay(25, TestContext.Current.CancellationToken);
                Assert.Equal(before, window.PlacementAdjustmentCount);
            }
            await Task.Delay(400, TestContext.Current.CancellationToken);
            Assert.Equal(before + 1, window.PlacementAdjustmentCount);
            Assert.True(DesktopWindowGeometry.IsContained(screen.WorkingArea, DesktopWindowGeometry.ReadFrame(window)));
            Assert.Equal(double.PositiveInfinity, window.MaxWidth); Assert.Equal(double.PositiveInfinity, window.MaxHeight);
        }
        finally { window.Close(); }
    }

    [Theory]
    [InlineData(1920, 68, 1920, 1020, 12)]
    [InlineData(-1920, 0, 1920, 1040, 9)]
    [InlineData(0, -1440, 2560, 1400, 16)]
    public void MaximizedCorrectionIncludesInvisibleBordersWithoutChangingVisibleWorkArea(int x, int y, int w, int h, int border)
    {
        var area = new PixelRect(x, y, w, h);
        var oldVisible = new PixelRect(70, 80, 1500, 900);
        var oldOuter = new PixelRect(70 - border, 80 - border, 1500 + border * 2, 900 + border * 2);
        var target = DesktopWindowGeometry.ExpandForInvisibleBorders(area, oldOuter, oldVisible);
        Assert.Equal(new PixelRect(x - border, y - border, w + border * 2, h + border * 2), target);
        Assert.True(DesktopWindowGeometry.FillsArea(area, new PixelRect(target.X + border, target.Y + border, target.Width - border * 2, target.Height - border * 2)));
    }
}
