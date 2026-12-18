using AlbumSelector.App;
using AlbumSelector.ExportUI;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public class PopupBoundsTests
{
    [Theory]
    [InlineData(0, 0, 1920, 1128, 1.5)]
    [InlineData(0, 0, 1366, 728, 1.25)]
    [InlineData(-1920, 40, 1920, 1040, 2)]
    [InlineData(1920, -900, 1280, 860, 1.5)]
    [InlineData(0, 0, 800, 440, 2)]
    [InlineData(0, 24, 1440, 851, 1)] // Retina-style desktop coordinates; rendering may independently be 2x.
    [InlineData(48, 0, 1872, 1080, 1.75)] // Left taskbar, fractional scale.
    [InlineData(0, -2160, 3840, 2112, 2.5)]
    [InlineData(-1080, 0, 1080, 1872, 1.25)] // Portrait monitor.
    [InlineData(0, 0, 7680, 4272, 3)]
    public void PlacementRespectsDpiTaskbarsAndNegativeMonitorOrigins(int x, int y, int width, int height, double scale)
    {
        var work = new PixelRect(x, y, width, height); var decoration = new Size(16, 48);
        var client = ScreenAwareWindow.ClientLimit(work, scale, decoration);
        var frame = new Size(client.Width + decoration.Width, client.Height + decoration.Height);
        var position = ScreenAwareWindow.ClampPosition(work, scale, frame, new PixelPoint(-5000, 5000));
        Assert.True(position.X >= work.X && position.Y >= work.Y);
        Assert.True(position.X + Math.Ceiling(frame.Width * scale) <= work.Right);
        Assert.True(position.Y + Math.Ceiling(frame.Height * scale) <= work.Bottom);
        Assert.True(client.Width > 0 && client.Height > 0);
    }

    [AvaloniaFact]
    public async Task EveryDesktopPopupFitsAScaledWorkAreaAndRetainsReachableContent()
    {
        await using var vm = new MainViewModel(new UserPreferences());
        Window[] windows = [new HelpWindow(), new DriveSetupWindow(), new PublicDriveWindow(false),
            new BestShotSettingsWindow(new()), new ExportWindow(vm), new ViewerWindow(vm),
            new BestShotWindow(vm, new([], [], [], [], [])), Dialogs.Create("Settings", 700, 1100)];
        var form = new StackPanel();
        for (int i = 0; i < 30; i++) form.Children.Add(new TextBox { Text = $"Setting {i}" });
        var lastField = new Button { Content = "Close settings" }; form.Children.Add(lastField); windows[^1].Content = form;
        foreach (var window in windows)
        {
            try
            {
                var responsive = Assert.IsAssignableFrom<ScreenAwareWindow>(window);
                window.Show(); await Task.Delay(25, TestContext.Current.CancellationToken); window.UpdateLayout();
                var work = new PixelRect(-1366, 0, 1366, 728); responsive.FitToWorkingArea(work, 1.5); window.UpdateLayout();
                Assert.InRange(window.Width, 1, 1366 / 1.5 - 40);
                Assert.InRange(window.Height, 1, 728 / 1.5 - 72);
                Assert.True(window.MinWidth <= window.MaxWidth && window.MinHeight <= window.MaxHeight);
                Assert.True(window.Position.X >= work.X && window.Position.Y >= work.Y);
                Assert.True(window.Position.X + Math.Ceiling((window.Width + 16) * 1.5) <= work.Right);
                Assert.True(window.Position.Y + Math.Ceiling((window.Height + 48) * 1.5) <= work.Bottom);
                await Task.Delay(25, TestContext.Current.CancellationToken); window.UpdateLayout();
                var scroll = Assert.IsType<ScrollViewer>(window.Content);
                Assert.False(scroll.AllowAutoHide); Assert.True(scroll.Viewport.Height <= window.Height + 1, $"{window.Title}: viewport {scroll.Viewport.Height}, window {window.Height}");
                // Scrollbar reservation can change the viewport during the first layout after a native resize.
                await Task.Delay(25, TestContext.Current.CancellationToken); window.UpdateLayout();
                scroll.Offset = new Vector(Math.Max(0, scroll.Extent.Width - scroll.Viewport.Width), Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height));
                await Task.Delay(25, TestContext.Current.CancellationToken); window.UpdateLayout();
                Assert.True(scroll.Offset.X + scroll.Viewport.Width >= scroll.Extent.Width - 1, $"{window.Title}: horizontal offset {scroll.Offset.X}, viewport {scroll.Viewport.Width}, extent {scroll.Extent.Width}; child {((Control)scroll.Content!).Width}, bounds {((Control)scroll.Content!).Bounds}, margin {((Control)scroll.Content!).Margin}");
                Assert.True(scroll.Offset.Y + scroll.Viewport.Height >= scroll.Extent.Height - 1, $"{window.Title}: vertical offset {scroll.Offset.Y}, viewport {scroll.Viewport.Height}, extent {scroll.Extent.Height}");
                if (window == windows[^1])
                {
                    lastField.BringIntoView(); window.UpdateLayout();
                    Assert.InRange(lastField.TranslatePoint(default, window)!.Value.Y, 0, window.ClientSize.Height - lastField.Bounds.Height);
                }
                // Moving to a larger screen must restore resize limits rather than leaving the small-screen cap.
                responsive.FitToWorkingArea(new PixelRect(0, 0, 2560, 1400), 1); Assert.True(window.MaxHeight > 1000);
            }
            finally { window.Close(); }
        }
    }

    [AvaloniaFact]
    public async Task SharedCategoryDialogCanScrollToCloseOnSmallDisplayAndStillRename()
    {
        var owner = new Window { Width = 1000, Height = 700 }; owner.Show();
        string category = "Family";
        var result = CategoryManagerDialog.ShowAsync(owner, () => [category], _ => 2, (_, replacement) => { category = replacement ?? ""; return Task.CompletedTask; });
        var dialog = Assert.IsType<ScreenAwareWindow>(Assert.Single(owner.OwnedWindows));
        try
        {
            dialog.FitToWorkingArea(new PixelRect(0, 0, 1280, 680), 2); await Task.Delay(25, TestContext.Current.CancellationToken); dialog.UpdateLayout();
            var picker = dialog.GetVisualDescendants().OfType<ComboBox>().Single(); picker.SelectedItem = "Family";
            dialog.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "CategoryNewName").Text = "Couples";
            var rename = dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RenameCategoryEverywhere");
            rename.BringIntoView(); dialog.UpdateLayout(); rename.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("Couples", category);
            var close = dialog.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Close")); close.BringIntoView(); dialog.UpdateLayout();
            var point = close.TranslatePoint(default, dialog)!.Value;
            Assert.InRange(point.Y, 0, dialog.ClientSize.Height - close.Bounds.Height);
            Assert.InRange(point.X, 0, dialog.ClientSize.Width - close.Bounds.Width);
            var directory = new DirectoryInfo(AppContext.BaseDirectory); while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "global.json"))) directory = directory.Parent;
            using var render = new RenderTargetBitmap(new PixelSize((int)dialog.Width, (int)dialog.Height), new Vector(96, 96)); render.Render(dialog); render.Save(Path.Combine(directory!.FullName, "artifacts", "POPUP-SMALL-DISPLAY.png"));
            close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.True(await result);
        }
        finally { dialog.Close(); owner.Close(); }
    }
}
