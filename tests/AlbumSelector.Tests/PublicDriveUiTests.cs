using AlbumSelector.App;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class PublicDriveUiTests
{
    [AvaloniaFact]
    public async Task LoadingTaskShowsAnAnimatedIndicatorUntilCompletion()
    {
        var main = new MainWindow(); main.Show();
        var finish = new TaskCompletionSource();
        var task = main.ViewModel.RunAsync("Loading Drive photographs", _ => finish.Task);
        main.UpdateLayout();
        var progress = main.FindControl<ProgressBar>("TaskProgress")!;
        Assert.True(progress.IsVisible); Assert.True(progress.IsIndeterminate);
        Assert.Contains("Loading Drive", main.ViewModel.Status);
        finish.SetResult(); await task; main.UpdateLayout(); Assert.False(progress.IsVisible);
        var closed = new TaskCompletionSource(); main.Closed += (_, _) => closed.TrySetResult(); main.Close(); await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }
    private static T Find<T>(Window window, string name) where T : Control => window.GetLogicalDescendants().OfType<T>().Single(c => c.Name == name);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublicLinkDialogValidatesAndReturnsTheLinkWithoutSignIn(bool configured)
    {
        var owner = new Window(); owner.Show();
        var dialog = new PublicDriveWindow(configured) { RequestedThemeVariant = ThemeVariant.Dark };
        var result = dialog.ShowDialog<PublicDriveRequest?>(owner); dialog.UpdateLayout();
        var open = Find<Button>(dialog, "OpenPublicDrive"); var link = Find<TextBox>(dialog, "PublicDriveLink");
        Assert.Equal("Open Drive link", dialog.Title);
        Assert.False(Find<Expander>(dialog, "DriveConnectionSettings").IsExpanded);
        link.Text = "https://example.com/folder"; open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(result.IsCompleted); Assert.Contains("HTTPS Google Drive", Find<TextBlock>(dialog, "PublicDriveError").Text);
        link.Text = "https://drive.google.com/drive/folders/public-folder?resourcekey=folder-key";
        if (!configured)
        {
            Find<Expander>(dialog, "DriveConnectionSettings").IsExpanded = true;
            Find<TextBox>(dialog, "PublicDriveApiKey").Text = "test-api-key";
            Find<CheckBox>(dialog, "RememberPublicDriveKey").IsChecked = true;
        }
        var artifact = Environment.GetEnvironmentVariable("ALBUMSELECTOR_ARTIFACTS");
        if (artifact is not null)
        {
            Find<TextBlock>(dialog, "PublicDriveError").Text = ""; dialog.UpdateLayout();
            using var image = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)dialog.Width, (int)dialog.Height), new Vector(96, 96));
            image.Render(dialog); image.Save(Path.Combine(artifact, configured ? "PUBLIC-DRIVE-LINK.png" : "PUBLIC-DRIVE-SETUP.png"));
        }
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); var request = await result;
        Assert.NotNull(request); Assert.Equal(link.Text, request.Link); Assert.Equal(!configured, request.RememberKey); owner.Close();
    }

    [AvaloniaFact]
    public async Task DriveLinkDoesNotRequireAnApiKeyInThePasteDialog()
    {
        var owner = new Window(); owner.Show(); var dialog = new PublicDriveWindow(false);
        var pending = dialog.ShowDialog<PublicDriveRequest?>(owner);
        Find<TextBox>(dialog, "PublicDriveLink").Text = "https://drive.google.com/drive/folders/private";
        Find<Button>(dialog, "OpenPublicDrive").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var request = await pending; Assert.NotNull(request); Assert.True(string.IsNullOrEmpty(request.ApiKey)); owner.Close();
    }

    [AvaloniaFact]
    public async Task SidebarExposesPublicLinkWithoutOAuthConfiguration()
    {
        var main = new MainWindow(); main.Show(); main.UpdateLayout();
        var button = main.FindControl<Button>("PublicDriveButton"); Assert.NotNull(button); Assert.True(button.IsVisible); Assert.True(button.IsEnabled);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (int i = 0; !main.OwnedWindows.OfType<PublicDriveWindow>().Any() && i < 100; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
        var dialog = Assert.Single(main.OwnedWindows.OfType<PublicDriveWindow>()); Assert.Empty(main.OwnedWindows.OfType<DriveSetupWindow>());
        dialog.Close(null);
        var closed = new TaskCompletionSource(); main.Closed += (_, _) => closed.SetResult(); main.Close(); await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }
}
