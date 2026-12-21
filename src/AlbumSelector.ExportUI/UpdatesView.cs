using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace AlbumSelector.ExportUI;

public sealed class UpdatesView : StackPanel
{
    private readonly TextBox repository = new() { Name = "UpdateRepository", PlaceholderText = "GitHub owner/repository" };
    private readonly CheckBox automatic = new() { Content = "Check for updates when the app opens" };
    private readonly CheckBox beta = new() { Content = "Include prereleases" };
    private readonly TextBlock status = new() { Name = "UpdateStatus", TextWrapping = TextWrapping.Wrap };
    private readonly Button check = new() { Name = "CheckForUpdates", Content = "Check for updates", MinHeight = 40 };
    private readonly Button download = new() { Name = "DownloadUpdate", Content = "Download verified update", IsVisible = false, MinHeight = 40 };
    private readonly Button install = new() { Name = "InstallUpdate", Content = "Install downloaded update", IsVisible = false, MinHeight = 40 };
    private readonly ProgressBar progress = new() { IsIndeterminate = true, IsVisible = false, Height = 6 };
    private readonly Button notes = new() { Content = "Release notes", MinHeight = 40, IsVisible = false };
    private readonly UpdatePreferences preferences = UpdatePreferences.Load();
    private readonly CancellationTokenSource lifetime = new();
    private readonly HttpClient client;
    private readonly Control owner;
    private AvailableUpdate? available;
    private string? downloaded;
    private bool busy;
    public event Action<bool>? Completed;

    public UpdatesView(Control owner, double maximumWidth = 640, HttpClient? client = null)
    {
        this.owner = owner; this.client = client ?? new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        MaxWidth = maximumWidth; Margin = new(16); Spacing = 12;
        repository.Text = preferences.Repository; automatic.IsChecked = preferences.CheckOnStartup; beta.IsChecked = preferences.IncludePrereleases;
        Children.Add(new TextBlock { Text = "App updates", FontSize = 22 });
        Children.Add(new TextBlock { Text = "Installed version " + UpdatePreferences.CurrentVersion });
        Children.Add(repository); Children.Add(automatic); Children.Add(beta); Children.Add(check); Children.Add(progress); Children.Add(status);
        notes.Click += async (_, _) => { if (available is not null) await TopLevel.GetTopLevel(owner)!.Launcher.LaunchUriAsync(available.Notes); };
        Children.Add(notes); Children.Add(download); Children.Add(install);
        Children.Add(new TextBlock
        {
            Text = OperatingSystem.IsAndroid() ?
            "Save the verified APK, then open it to use Android’s installer. Existing installations require the same signing certificate. Android may ask you to allow installation from this source." :
            OperatingSystem.IsIOS() ? "iPhone and iPad updates are distributed through the App Store or TestFlight." :
            "Downloads are checked against the published size and SHA-256. Installation starts only when you click Install. Save your work and close the app if the installer requests it. Portable users can save and extract the portable package from Release notes.",
            TextWrapping = TextWrapping.Wrap
        });
        var close = new Button { Content = "Save and close", MinHeight = 40 }; Children.Add(close);
        close.Click += (_, _) => { Save(); Completed?.Invoke(true); };
        automatic.IsCheckedChanged += (_, _) => Save(); beta.IsCheckedChanged += (_, _) => Save();
        check.Click += async (_, _) => await CheckAsync(); download.Click += async (_, _) => await DownloadAsync();
        install.Click += async (_, _) =>
        {
            if (busy || downloaded is null || available is null) return;
            var installer = downloaded; var update = available;
            busy = true; check.IsEnabled = download.IsEnabled = install.IsEnabled = false; progress.IsVisible = true;
            try
            {
                await ReleaseUpdateService.VerifyFileAsync(installer, update.Metadata, lifetime.Token);
                var file = await TopLevel.GetTopLevel(owner)!.StorageProvider.TryGetFileFromPathAsync(installer);
                if (file is null || !await TopLevel.GetTopLevel(owner)!.Launcher.LaunchFileAsync(file)) throw new IOException("The operating system could not open the installer.");
                status.Text = "Installer opened. Complete the system installation prompts; close Album Selector if requested.";
            }
            catch (Exception e) { status.Text = e.Message; }
            finally { busy = false; check.IsEnabled = download.IsEnabled = install.IsEnabled = true; progress.IsVisible = false; }
        };
        DetachedFromVisualTree += (_, _) => { lifetime.Cancel(); this.client.Dispose(); };
    }
    private void Save()
    {
        preferences.Repository = repository.Text?.Trim() ?? ""; preferences.CheckOnStartup = automatic.IsChecked == true;
        preferences.IncludePrereleases = beta.IsChecked == true; preferences.Save();
    }
    public async Task CheckAsync()
    {
        if (busy) return;
        busy = true; check.IsEnabled = download.IsEnabled = false; progress.IsVisible = true;
        available = null; downloaded = null; notes.IsVisible = download.IsVisible = install.IsVisible = false;
        try
        {
            Save(); status.Text = "Checking published GitHub releases…";
            var target = UpdatePreferences.Target();
            available = await new ReleaseUpdateService(client, preferences.Repository).CheckAsync(UpdatePreferences.CurrentVersion,
                target.Platform, target.Architecture, target.Type, preferences.IncludePrereleases, lifetime.Token);
            notes.IsVisible = download.IsVisible = available is not null;
            status.Text = target.Platform == "iOS" ? "Use the App Store or TestFlight to update." : available is null ?
                "You are up to date. No newer compatible published package was found." :
                $"Version {available.Version} is available ({available.Metadata.Size / 1048576d:0.#} MB). Signing: {available.Metadata.Signing}.";
        }
        catch (OperationCanceledException) { status.Text = "Update check cancelled or timed out."; }
        catch (Exception e) { status.Text = "Could not check for updates: " + e.Message; }
        finally { busy = false; check.IsEnabled = download.IsEnabled = true; progress.IsVisible = false; }
    }
    private async Task DownloadAsync()
    {
        if (busy || available is null) return;
        busy = true; check.IsEnabled = download.IsEnabled = false; progress.IsVisible = true;
        try
        {
            status.Text = "Downloading update… The package will be verified before installation is available.";
            // Separate from exit-cleared thumbnail sessions: an installer may still be running after app exit.
            string directory = Path.Combine(Path.GetTempPath(), "AlbumSelector", "Updates", Guid.NewGuid().ToString("N"));
            downloaded = await new ReleaseUpdateService(client, preferences.Repository).DownloadFileAsync(available, directory, lifetime.Token);
            install.IsVisible = OperatingSystem.IsWindows();
            if (OperatingSystem.IsWindows()) status.Text = "Download verified. Click Install downloaded update to start the installer.";
            else
            {
                var target = await TopLevel.GetTopLevel(owner)!.StorageProvider.SaveFilePickerAsync(new()
                {
                    Title = "Save verified update",
                    SuggestedFileName = available.Metadata.Filename,
                    ShowOverwritePrompt = true,
                    DefaultExtension = available.Metadata.PackageType,
                    FileTypeChoices = [new("Update package") { Patterns = ["*." + available.Metadata.PackageType] }]
                });
                if (target is null) { status.Text = "Save cancelled. You can download again later."; return; }
                if (!target.Name.EndsWith("." + available.Metadata.PackageType, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Choose an update filename ending with ." + available.Metadata.PackageType + "; photographs and project files cannot be replaced by an update download.");
                await using var input = File.OpenRead(downloaded); await using var output = await target.OpenWriteAsync();
                if (output.CanSeek) output.SetLength(0); await input.CopyToAsync(output, lifetime.Token);
                status.Text = "Verified package saved. Open the saved file to install using your operating system.";
            }
        }
        catch (OperationCanceledException) { status.Text = "Download cancelled or timed out."; }
        catch (Exception e) { status.Text = "Update download failed: " + e.Message; downloaded = null; install.IsVisible = false; }
        finally { busy = false; check.IsEnabled = download.IsEnabled = true; progress.IsVisible = false; }
    }
    public static Task<bool> ShowAsync(Control owner)
    {
        var view = new UpdatesView(owner, Math.Min(640, Math.Max(1, TopLevel.GetTopLevel(owner)!.Bounds.Width - 80)));
        view.AttachedToVisualTree += async (_, _) => await view.CheckAsync();
        return CopyConflictDialogs.ShowAsync<bool>(owner, view, done => view.Completed += done, "App updates", height: 640);
    }
}
