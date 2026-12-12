using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace AlbumSelector.App;

public partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }
    private bool closing;
    private ViewerWindow? viewer;
    private bool currentScrollQueued;
    private bool focusCurrentPhoto;
    private Photo? trackedCurrentPhoto;
    public MainWindow()
    {
        ViewModel = new(); DataContext = ViewModel;
        AvaloniaXamlLoader.Load(this);
        Width = Math.Clamp(ViewModel.Preferences.Width, 1040, 2400); Height = Math.Clamp(ViewModel.Preferences.Height, 640, 1600);
        ApplyTheme(ViewModel.Preferences.Theme);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        ViewModel.PropertyChanged += CurrentPhotoChanged;
        ViewModel.ViewRefreshed += QueueCurrentIntoView;
        Closed += (_, _) => { ViewModel.PropertyChanged -= CurrentPhotoChanged; ViewModel.ViewRefreshed -= QueueCurrentIntoView; };
        Closing += async (_, e) =>
        {
            if (closing) return;
            e.Cancel = true;
            if (ViewModel.Busy) { ViewModel.Status = "Cancel or finish the background task before closing."; return; }
            ViewModel.Preferences.Width = Width; ViewModel.Preferences.Height = Height;
            await ViewModel.FlushAsync();
            if (ViewModel.SaveStatus == "Save failed") return;
            await ViewModel.DisposeAsync(); closing = true; Close();
        };
        Opened += async (_, _) =>
        {
            string? path = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(x => x.EndsWith(".albumproject", StringComparison.OrdinalIgnoreCase));
            if (path is not null) await Guard(() => ViewModel.OpenProjectAsync(path));
            QueueCurrentIntoView();
            if (Environment.GetCommandLineArgs().Contains("--smoke-test"))
            {
                await Task.Delay(1500); File.WriteAllText(Path.Combine(AppPaths.Data, "smoke-test.txt"), $"Launched {DateTime.UtcNow:O}"); Close();
            }
            if (Environment.GetCommandLineArgs().Contains("--benchmark-startup"))
            {
                using var process = System.Diagnostics.Process.GetCurrentProcess();
                double startupMs = System.Diagnostics.Stopwatch.GetElapsedTime(Program.StartupTimestamp).TotalMilliseconds;
                await Task.Delay(1000); process.Refresh();
                double cpuBefore = process.TotalProcessorTime.TotalMilliseconds;
                var timer = System.Diagnostics.Stopwatch.StartNew();
                await Task.Delay(2000); process.Refresh();
                var report = new
                {
                    definition = "Process entry to Window.Opened; empty gallery; host has SDK installed; no cold-cache control",
                    startupMs,
                    idleWorkingSetMiB = process.WorkingSet64 / 1048576d,
                    peakWorkingSetMiB = process.PeakWorkingSet64 / 1048576d,
                    idleCpuPercentAllLogicalCores = 100 * (process.TotalProcessorTime.TotalMilliseconds - cpuBefore) / timer.Elapsed.TotalMilliseconds / Environment.ProcessorCount,
                    photos = 0,
                    aiModelsLoaded = false,
                    runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription
                };
                await File.WriteAllTextAsync(Path.Combine(AppPaths.Data, "startup-benchmark.json"), System.Text.Json.JsonSerializer.Serialize(report, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                Close();
            }
        };
    }
    private void CurrentPhotoChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Current) && !ReferenceEquals(trackedCurrentPhoto, ViewModel.Current))
        { trackedCurrentPhoto = ViewModel.Current; QueueCurrentIntoView(); }
    }
    private void QueueCurrentIntoView()
    {
        if (currentScrollQueued || viewer?.IsVisible == true) return;
        currentScrollQueued = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            currentScrollQueued = false;
            if (!IsVisible || viewer?.IsVisible == true) { focusCurrentPhoto = false; return; }
            var photo = ViewModel.Current; int index = photo is null ? -1 : ViewModel.Visible.IndexOf(photo);
            var gallery = this.FindControl<ListBox>("Gallery");
            int row = index / Math.Clamp(ViewModel.Columns, 2, 6);
            if (index >= 0 && row < ViewModel.Rows.Count && gallery is not null)
            {
                // Do not move a card underneath an in-progress mouse click or double-click.
                if (!focusCurrentPhoto && gallery.GetVisualDescendants().OfType<PhotoTile>()
                    .Any(tile => ReferenceEquals(tile.DataContext, photo) && tile.IsPointerOver)) return;
                gallery.ScrollIntoView(ViewModel.Rows[row]); gallery.UpdateLayout();
                if (focusCurrentPhoto && IsActive)
                    gallery.GetVisualDescendants().OfType<PhotoTile>().FirstOrDefault(tile => ReferenceEquals(tile.DataContext, photo))?.Focus();
            }
            focusCurrentPhoto = false;
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }
    private void NavigateGallery(int delta) { focusCurrentPhoto = true; ViewModel.Navigate(delta); QueueCurrentIntoView(); }
    private async Task Guard(Func<Task> action)
    {
        if (ViewModel.Busy) { ViewModel.Status = "Wait for the current task or cancel it first."; return; }
        try { await action(); }
        catch (Exception e) { ViewModel.Status = e.Message; await Dialogs.Message(this, "Unable to complete this action", e.Message); }
    }
    private static FilePickerFileType Projects => new("Album Selector project") { Patterns = ["*.albumproject"] };
    private async void NewProject(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        var file = await StorageProvider.SaveFilePickerAsync(new() { Title = "Create project", SuggestedFileName = "My Album.albumproject", DefaultExtension = "albumproject", FileTypeChoices = [Projects] });
        if (file?.TryGetLocalPath() is { } path)
        {
            if (File.Exists(path)) throw new IOException("A project already exists here. Open it or choose a different name.");
            await ViewModel.OpenProjectAsync(path);
        }
    });
    private async void OpenProject(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "Open project", AllowMultiple = false, FileTypeFilter = [Projects] });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) await ViewModel.OpenProjectAsync(path);
    });
    private async void AddFolder(object? sender, RoutedEventArgs e) => await Guard(AddLocalFoldersAsync);
    private async Task AddLocalFoldersAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Add a photograph folder", AllowMultiple = true });
        foreach (var folder in folders) if (folder.TryGetLocalPath() is { } path) await ViewModel.AddFolderAsync(path);
    }
    private async void RefreshSources(object? sender, RoutedEventArgs e) => await Guard(async () =>
    { foreach (var source in ViewModel.Sources.Where(s => s.Kind == "local").ToArray()) await ViewModel.AddFolderAsync(source.Location); });
    private void ClearFolderFilter(object? sender, RoutedEventArgs e) => ViewModel.ClearFolder();
    private void FilterChanged(object? sender, SelectionChangedEventArgs e)
    { if (sender is ComboBox { SelectedItem: string filter }) ViewModel.SetFilterCommand.Execute(filter); }
    private void SmallerTiles(object? sender, RoutedEventArgs e) => ViewModel.Columns = Math.Min(6, ViewModel.Columns + 1);
    private void LargerTiles(object? sender, RoutedEventArgs e) => ViewModel.Columns = Math.Max(2, ViewModel.Columns - 1);
    private void ShowViewer(object? sender, RoutedEventArgs e) => OpenViewer();
    private void PreviewDoubleTapped(object? sender, TappedEventArgs e) => OpenViewer();
    public void OpenViewer()
    {
        if (ViewModel.Current is null) return;
        if (viewer is not null) { viewer.Activate(); return; }
        viewer = new(ViewModel); viewer.Closed += (_, _) => { viewer = null; focusCurrentPhoto = true; QueueCurrentIntoView(); }; viewer.Show(this);
    }
    private async void ExportSelection(object? sender, RoutedEventArgs e)
    {
        if (!ViewModel.All.Any(p => p.IsSelected)) { ViewModel.Status = "Select photographs using the Keep checkboxes or Space before exporting."; return; }
        await new ExportWindow(ViewModel).ShowDialog(this);
    }
    private async void RecentProjects(object? sender, RoutedEventArgs e)
    {
        var dialog = Dialogs.Create("Recent projects", 650, 420); var panel = new StackPanel { Margin = new Thickness(24), Spacing = 10 };
        foreach (var path in ViewModel.Preferences.RecentProjects)
        {
            var button = new Button { Content = path, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, IsEnabled = File.Exists(path) };
            button.Click += async (_, _) => { dialog.Close(); await Guard(() => ViewModel.OpenProjectAsync(path)); }; panel.Children.Add(button);
        }
        if (panel.Children.Count == 0) panel.Children.Add(new TextBlock { Text = "Your projects will appear here after you create or open one." });
        dialog.Content = new ScrollViewer { Content = panel }; await dialog.ShowDialog(this);
    }
    private async void OpenPublicDrive(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        await ViewModel.Drive.LoadPublicConfigurationAsync();
        var dialog = new PublicDriveWindow(ViewModel.Drive.HasPublicApiKey);
        if (await dialog.ShowDialog<PublicDriveRequest?>(this) is not { } request) return;
        if (!string.IsNullOrWhiteSpace(request.ApiKey))
        {
            ViewModel.Drive.PublicApiKey = request.ApiKey;
            if (request.RememberKey)
                await File.WriteAllTextAsync(Path.Combine(AppPaths.Data, "drive-public.json"), System.Text.Json.JsonSerializer.Serialize(new { ApiKey = request.ApiKey }));
        }
        await ViewModel.AddDriveAsync(request.Link, "Public Drive", publicAccess: true);
    });

    private async void ConnectDrive(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        string configuration = Path.Combine(AppContext.BaseDirectory, "oauth.json");
        try { await GoogleDriveService.ReadConfigurationAsync(configuration); }
        catch (InvalidOperationException)
        {
            ViewModel.Status = "Google Drive isn't enabled in this copy. Local folders are ready to use.";
            if (await new DriveSetupWindow().ShowDialog<bool>(this)) await AddLocalFoldersAsync();
            return;
        }
        await ViewModel.RunAsync("Connecting Google Drive", ct => ViewModel.Drive.ConnectAsync(configuration, ct));
        if (!ViewModel.Drive.IsConnected) return;
        string? input = await Dialogs.Prompt(this, "Browse Google Drive", "Paste a Drive folder link, or enter root for My Drive / sharedWithMe for shared files.", "root");
        if (string.IsNullOrWhiteSpace(input)) return;
        string id = input;
        if (Uri.IsWellFormedUriString(input, UriKind.Absolute))
        {
            var link = GoogleDriveService.ParseLink(input);
            if (!link.IsFolder) { await Dialogs.Message(this, "Folder required", "This import currently accepts folder links. Individual file links are not yet supported by the import interface."); return; }
            id = link.Id;
        }
        else if (input is not ("root" or "sharedWithMe")) throw new FormatException("Use a Drive folder link, root or sharedWithMe.");
        await ViewModel.AddDriveAsync(id, input == "root" ? "My Drive" : input == "sharedWithMe" ? "Shared with me" : "Drive folder");
    });
    private async void BestShots(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        var settings = new BestShotSettingsWindow(ViewModel.Preferences.BestShot ?? new());
        await settings.ShowDialog(this);
        if (settings.SelectedOptions is not { } options) return;
        ViewModel.Preferences.BestShot = options; ViewModel.Preferences.Save();
        await ViewModel.RunAsync("Analysing similar moments", async ct =>
        {
            var engine = new BestShotService(Path.Combine(AppContext.BaseDirectory, "models"));
            var results = await Task.Run(() => engine.AnalyseDetailedAsync(ViewModel.All.Where(p => p.DriveId is null).ToArray(), options,
                new Progress<ExportProgress>(p => ViewModel.Status = $"Analysing {p.Completed}/{p.Total}: {p.File}"), ct), ct);
            await ViewModel.PersistAnalysisAsync();
            ViewModel.Status = $"{results.Groups.Count} groups · {results.Standalone.Count} standalone assessments · {results.Failures.Count} unavailable. Selections preserved.";
            ViewModel.RefreshView();
            await new BestShotWindow(ViewModel, results).ShowDialog(this);
        });
    });
    private async void OpenSettings(object? sender, RoutedEventArgs e)
    {
        var window = Dialogs.Create("Settings", 700, 600);
        string version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "";
        var technical = new Expander { Name = "TechnicalInformation", Header = "Technical information", IsExpanded = false };
        technical.PropertyChanged += (_, args) =>
        {
            if (args.Property == Expander.IsExpandedProperty && technical.IsExpanded && technical.Content is null)
                technical.Content = new TextBlock { Text = HardwareService.Diagnostics(), TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 11 };
        };
        var theme = new ComboBox { ItemsSource = new[] { "Dark", "Light", "System" }, SelectedItem = ViewModel.Preferences.Theme };
        theme.SelectionChanged += (_, _) => { if (theme.SelectedItem is string t) { ViewModel.Preferences.Theme = t; ApplyTheme(t); } };
        var workers = new NumericUpDown { Minimum = 1, Maximum = 8, Value = ViewModel.Preferences.Workers };
        var target = new NumericUpDown { Minimum = 1, Maximum = 50000, Value = ViewModel.Preferences.SelectionTarget };
        var clear = new Button { Content = "Clear disposable thumbnail cache" };
        var repository = new TextBox { Text = ViewModel.Preferences.UpdateRepository, PlaceholderText = "GitHub owner/repository (optional)" };
        var beta = new CheckBox { Content = "Include beta releases", IsChecked = ViewModel.Preferences.BetaUpdates };
        var update = new Button { Content = "Check for updates manually" };
        var updateStatus = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var openRelease = new Button { Content = "Open release notes and downloads", IsVisible = false };
        Uri? releaseUri = null;
        openRelease.Click += async (_, _) => { if (releaseUri is not null) await Launcher.LaunchUriAsync(releaseUri); };
        update.Click += async (_, _) => await Guard(async () =>
        {
            update.IsEnabled = false;
            try
            {
                using var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };
                string platform = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "macOS" : "Linux";
                string architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
                string package = platform == "Windows" ? "exe" : platform == "macOS" ? "dmg" : "deb";
                string current = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(App).Assembly)?.InformationalVersion?.Split('+')[0]
                    ?? typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
                var available = await new ReleaseUpdateService(client, repository.Text?.Trim() ?? "").CheckAsync(current, platform, architecture, package, beta.IsChecked == true);
                releaseUri = available?.Notes; openRelease.IsVisible = available is not null;
                updateStatus.Text = available is null ? $"Current version {current}. No compatible newer published package found." : $"Version {available.Version} available. Signing: {available.Metadata.Signing}. Review the release before downloading.";
            }
            finally { update.IsEnabled = true; }
        });
        clear.Click += (_, _) => { ViewModel.Images.TrimDiskCache(0); ViewModel.Status = "Thumbnail cache cleared. Visible thumbnails will rebuild as needed."; };
        var disconnect = new Button { Content = "Disconnect Google Drive" };
        disconnect.Click += async (_, _) => { await ViewModel.Drive.DisconnectAsync(); ViewModel.Status = "Google credentials removed from this device."; };
        var backup = new Button { Content = "Save project as / backup" };
        var relocate = new Button { Content = "Relocate selected sidebar source" };
        relocate.Click += async (_, _) =>
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Locate the source folder's new location" });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path) await Guard(() => ViewModel.RelocateCurrentSourceAsync(path));
        };
        backup.Click += async (_, _) =>
        {
            var file = await StorageProvider.SaveFilePickerAsync(new() { Title = "Save project backup", SuggestedFileName = "Album-backup.albumproject", FileTypeChoices = [Projects] });
            if (file?.TryGetLocalPath() is { } path)
            {
                if (File.Exists(path)) { ViewModel.Status = "Choose a new backup filename."; return; }
                await Guard(() => ViewModel.SaveAsAsync(path));
            }
        };
        var close = new Button { Content = "Save settings", Classes = { "accent" } };
        close.Click += (_, _) => { ViewModel.Preferences.UpdateRepository = repository.Text?.Trim() ?? ""; ViewModel.Preferences.BetaUpdates = beta.IsChecked == true; ViewModel.Preferences.Workers = (int)(workers.Value ?? 2); ViewModel.Preferences.SelectionTarget = (int)(target.Value ?? 100); ViewModel.Preferences.Save(); ViewModel.RefreshView(); window.Close(); };
        window.Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(28),
                Spacing = 12,
                Children =
        { new TextBlock { Text = "Settings", FontSize = 24 }, new TextBlock { Text = "Album Selector " + version, FontSize = 12, Opacity = .65 },
            new TextBlock { Text = "Appearance", FontSize = 20 }, theme, new TextBlock { Text = "Thumbnail workers (applies on next launch)" }, workers,
            new TextBlock { Text = "Photo selection goal" }, target,
            new TextBlock { Text = "A reference count for your album. You can choose more or fewer photos; this does not limit selection or select photos automatically.", TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 }, clear, disconnect, backup, relocate,
            new TextBlock { Text = "Optional updates · GitHub Releases" }, repository, beta, update, updateStatus, openRelease,
            technical, close }
            }
        };
        await window.ShowDialog(this);
    }
    private void ApplyTheme(string theme) => Application.Current!.RequestedThemeVariant = theme switch { "Light" => ThemeVariant.Light, "Dark" => ThemeVariant.Dark, _ => ThemeVariant.Default };
    private async void OpenHelp(object? sender, RoutedEventArgs e) => await new HelpWindow().ShowDialog(this);
    private async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is TextBox or NumericUpDown || (e.Source is Control control && control.FindAncestorOfType<TextBox>() is not null)) return;
        bool command = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        if (command)
        {
            switch (e.Key)
            {
                case Key.A: ViewModel.SelectVisibleCommand.Execute(null); break;
                case Key.S: await ViewModel.FlushAsync(); break;
                case Key.Z: ViewModel.UndoCommand.Execute(null); break;
                case Key.Y: ViewModel.RedoCommand.Execute(null); break;
                case Key.F: this.FindControl<TextBox>("SearchBox")?.Focus(); break;
                case Key.N: NewProject(null, e); break;
                case Key.O: OpenProject(null, e); break;
                default: return;
            }
        }
        else switch (e.Key)
            {
                case Key.Left: NavigateGallery(-1); break;
                case Key.Right: NavigateGallery(1); break;
                case Key.Up: NavigateGallery(-ViewModel.Columns); break;
                case Key.Down: NavigateGallery(ViewModel.Columns); break;
                case Key.Space: ViewModel.ToggleCurrent(); break;
                case Key.Enter: OpenViewer(); break;
                case Key.F: if (ViewModel.Current is { } f) f.IsFavourite = !f.IsFavourite; break;
                case Key.X: if (ViewModel.Current is { } x) x.IsRejected = !x.IsRejected; break;
                case Key.P: if (ViewModel.Current is { } p) p.IsSelected = true; break;
                case >= Key.D0 and <= Key.D5: if (ViewModel.Current is { } r) r.Rating = e.Key - Key.D0; break;
                case Key.F5: RefreshSources(null, e); break;
                case Key.F11: WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen; break;
                default: return;
            }
        e.Handled = true;
    }
}
