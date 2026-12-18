using AlbumSelector.App;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public class MainWindowBoundsTests
{
    [AvaloniaTheory]
    [InlineData(0, 0, 1920, 1128, 1.5)]
    [InlineData(-1920, 40, 1920, 1040, 1.25)]
    [InlineData(0, 24, 1440, 851, 1)]
    [InlineData(48, 0, 1872, 1080, 1.75)]
    [InlineData(0, -2160, 3840, 2112, 2.5)]
    [InlineData(0, 0, 1366, 728, 1.75)]
    public async Task OversizedSavedMainWindowFitsOneMonitorWithoutWrappingTheGallery(int x, int y, int width, int height, double scaling)
    {
        var preferences = UserPreferences.Load(); preferences.Width = 2400; preferences.Height = 1600; preferences.Save();
        var window = new MainWindow(); Assert.Equal(2400, window.Width);
        try
        {
            window.Show(); await Task.Delay(30, TestContext.Current.CancellationToken); window.UpdateLayout();
            var screen = window.Screens.ScreenFromPoint(window.Position)!;
            Assert.True(window.Position.X >= screen.WorkingArea.X && window.Position.Y >= screen.WorkingArea.Y);
            Assert.True(window.Position.X + Math.Ceiling((window.Width + 16) * screen.Scaling) <= screen.WorkingArea.Right);
            Assert.True(window.Position.Y + Math.Ceiling((window.Height + 48) * screen.Scaling) <= screen.WorkingArea.Bottom);
            var work = new PixelRect(x, y, width, height); window.FitToWorkingArea(work, scaling); window.UpdateLayout();
            Assert.True(window.Position.X >= work.X && window.Position.Y >= work.Y);
            Assert.True(window.Position.X + Math.Ceiling((window.Width + 16) * scaling) <= work.Right);
            Assert.True(window.Position.Y + Math.Ceiling((window.Height + 48) * scaling) <= work.Bottom);
            bool compact = window.Width < 1040 || window.Height < 640;
            if (compact)
            {
                var scroll = Assert.IsType<ScrollViewer>(window.Content);
                var layout = Assert.IsType<Grid>(scroll.Content);
                Assert.True(double.IsFinite(layout.Width) && double.IsFinite(layout.Height));
                Assert.True(layout.Width >= 1040 && layout.Height >= 640);
            }
            else Assert.IsType<Grid>(window.Content);
            await Task.Delay(25, TestContext.Current.CancellationToken); window.UpdateLayout();
            var export = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Export selection"));
            if (compact) { export.BringIntoView(); window.UpdateLayout(); }
            Assert.True(export.TranslatePoint(new Point(export.Bounds.Width, 0), window)!.Value.X <= window.ClientSize.Width + 1);
            var sidebar = window.FindControl<Border>("Sidebar")!;
            if (!compact)
            {
                Assert.True(sidebar.Bounds.Height <= window.ClientSize.Height);
                Assert.True(window.FindControl<ScrollViewer>("PhotoDetailsScroll")!.Bounds.Height <= window.ClientSize.Height);
            }
        }
        finally
        {
            var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close(); await closed.Task;
        }
    }
}
