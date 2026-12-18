using AlbumSelector.App;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class ShellLayoutTests
{
    [AvaloniaTheory]
    [InlineData(1040, 640)]
    [InlineData(1280, 720)]
    [InlineData(1440, 900)]
    public async Task SidebarRemainsScrollableAndHelpNeverOverlapsTheFooter(int width, int height)
    {
        var window = new MainWindow { Width = width, Height = height, RequestedThemeVariant = ThemeVariant.Dark };
        window.ViewModel.Status = "Google Drive isn't enabled in this copy. Ask your app provider for a Google Drive-enabled build. Local folders are ready to use, and your photographs, selections and project remain available without Google sign-in.";
        window.Show(); window.UpdateLayout();
        var sidebar = window.FindControl<Border>("Sidebar")!;
        var footer = window.FindControl<Border>("StatusFooter")!;
        var scroll = window.FindControl<ScrollViewer>("SidebarScroll")!;
        var help = window.FindControl<Button>("HelpButton")!;
        var settings = window.FindControl<Button>("SettingsButton")!;
        double Top(Control control) => control.TranslatePoint(default, window)!.Value.Y;
        Assert.True(Top(help) >= Top(sidebar));
        Assert.True(Top(help) + help.Bounds.Height <= Top(footer));
        Assert.True(Top(settings) + settings.Bounds.Height <= Top(help));
        var status = window.FindControl<TextBlock>("TaskStatus")!;
        var counts = window.FindControl<TextBlock>("PhotoCounts")!;
        Assert.True(Top(counts) + counts.Bounds.Height <= Top(status));
        Assert.True(Top(status) + status.Bounds.Height <= Top(footer) + footer.Bounds.Height);
        Assert.InRange(status.Bounds.Width, 1, width);
        scroll.Offset = new(0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)); window.UpdateLayout();
        var assign = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Assign to selected"));
        Assert.True(Top(assign) >= Top(scroll) - 1);
        Assert.True(Top(assign) + assign.Bounds.Height <= Top(scroll) + scroll.Bounds.Height + 1);
        if (height == 640) Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
        scroll.Offset = default; window.UpdateLayout();
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        using var image = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96)); image.Render(window);
        image.Save(Path.Combine(root!.FullName, "artifacts", $"SHELL-FIX-{width}x{height}.png"));
        var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close(); await closed.Task;
    }

    [AvaloniaFact]
    public async Task ClickingUnconfiguredDriveShowsReadableHelpWithoutStartingAuthentication()
    {
        using var folder = new TestFolder();
        var model = new MainViewModel(driveConfigurationFile: folder.File("unconfigured.json"));
        Assert.False(File.Exists(model.DriveConfigurationFile));
        var window = new MainWindow(model); window.Show();
        window.FindControl<Button>("GoogleDriveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (int i = 0; !window.OwnedWindows.OfType<DriveSetupWindow>().Any() && i < 50; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
        var setup = Assert.Single(window.OwnedWindows.OfType<DriveSetupWindow>());
        Assert.False(window.ViewModel.Drive.IsConnected); Assert.False(window.ViewModel.Busy);
        Assert.DoesNotContain(".md", window.ViewModel.Status, StringComparison.OrdinalIgnoreCase);
        setup.GetLogicalDescendants().OfType<Button>().Single(b => b.Name == "ReadDriveHelp").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var help = Assert.Single(setup.OwnedWindows.OfType<HelpWindow>());
        var topics = help.GetLogicalDescendants().OfType<TabControl>().Single(); Assert.Equal(1, topics.SelectedIndex);
        Assert.Contains("app provider", HelpWindow.DriveHelp);
        Assert.DoesNotContain(".md", HelpWindow.DriveHelp, StringComparison.OrdinalIgnoreCase);
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        setup.UpdateLayout(); using (var image = new RenderTargetBitmap(new PixelSize(580, 430), new Vector(96, 96)))
        { image.Render(setup); image.Save(Path.Combine(root!.FullName, "artifacts", "DRIVE-SETUP-HELP.png")); }
        help.Close(); setup.GetLogicalDescendants().OfType<Button>().Single(b => b.Name == "CloseDriveSetup").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close(); await closed.Task;
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"ClientId\":\" \"}")]
    [InlineData("not json")]
    public async Task InvalidDriveSetupProducesAnEndUserMessage(string json)
    {
        using var folder = new TestFolder(); string path = folder.File("configuration.json"); await File.WriteAllTextAsync(path, json);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => GoogleDriveService.ReadConfigurationAsync(path));
        Assert.Contains("app provider", error.Message); Assert.Contains("local folders", error.Message);
        Assert.DoesNotContain(".md", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
