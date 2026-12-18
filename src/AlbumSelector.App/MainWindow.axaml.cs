using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AlbumSelector.ExportUI;

namespace AlbumSelector.App;

public partial class MainWindow : ScreenAwareWindow
{
    // Normal layouts keep independent scrolling. Tiny logical work areas get a bounded,
    // scrollable workspace so the header/details stay reachable without unbounded gallery measure.
    protected override bool ScrollWindowContent => Math.Min(Width, ClientSize.Width > 0 ? ClientSize.Width : Width) < 1040 || Math.Min(Height, ClientSize.Height > 0 ? ClientSize.Height : Height) < 640;
    // A restored oversized window can overlap a second monitor more than its launch monitor.
    // Keep it on the monitor containing its title-bar origin instead of choosing by overlap area.
    protected override Avalonia.Platform.Screen? TargetScreen() => IsInitialPlacement && WindowState == WindowState.Normal
        ? Screens.ScreenFromPoint(Position) ?? base.TargetScreen()
        : base.TargetScreen();
    public MainViewModel ViewModel { get; }
    private bool closing;
    private bool closeInProgress;
    private ViewerWindow? viewer;
    private bool currentScrollQueued;
    private bool focusCurrentPhoto;
    private Photo? trackedCurrentPhoto;
    public MainWindow() : this(new MainViewModel()) { }
    public MainWindow(MainViewModel model)
    {
        ViewModel = model; DataContext = ViewModel;
        AvaloniaXamlLoader.Load(this);
        Width = Math.Clamp(ViewModel.Preferences.Width, 1040, 2400); Height = Math.Clamp(ViewModel.Preferences.Height, 640, 1600);
        ApplyTheme(ViewModel.Preferences.Theme);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        this.FindControl<ListBox>("SourceFolders")!.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsRightButtonPressed || e.Source is not Control control) return;
            var item = control as ListBoxItem ?? control.FindAncestorOfType<ListBoxItem>();
            if (item?.DataContext is FolderItem folder) ViewModel.CurrentFolder = folder;
        }, RoutingStrategies.Tunnel);
        ViewModel.PropertyChanged += CurrentPhotoChanged;
        ViewModel.ViewRefreshed += QueueCurrentIntoView;
        Closed += (_, _) => { ViewModel.PropertyChanged -= CurrentPhotoChanged; ViewModel.ViewRefreshed -= QueueCurrentIntoView; };
        Closing += async (_, e) =>
        {
            if (closing) return;
            e.Cancel = true;
            if (closeInProgress) return;
            closeInProgress = true;
            try
            {
                if (ViewModel.Busy) { ViewModel.Status = "Cancel or finish the background task before closing."; return; }
                ViewModel.Preferences.Width = Width; ViewModel.Preferences.Height = Height;
                await ViewModel.FlushAsync();
                if (ViewModel.SaveStatus == "Save failed") return;
                // Application-exit prompts belong to the desktop host, not embedded/design windows.
                if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime && ViewModel.All.Count > 0 && ViewModel.Preferences.PromptForProjectCopyOnExit && !await ConfirmProjectCopyBeforeCloseAsync()) return;
                await ViewModel.DisposeAsync(); closing = true; Close();
            }
            finally { closeInProgress = false; }
        };
        Opened += async (_, _) =>
        {
            string? path = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(x => x.EndsWith(".albumproject", StringComparison.OrdinalIgnoreCase));
            if (path is not null) await Guard(() => ViewModel.OpenProjectAsync(path));
            QueueCurrentIntoView();
            if (!Environment.GetCommandLineArgs().Contains("--smoke-test") && Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime)
                _ = CheckStartupUpdateAsync();
            if (Environment.GetCommandLineArgs().Contains("--smoke-test"))
            {
                await Task.Delay(1500);
                var samples = new List<object>(); var outcomes = new List<bool>();
                void Capture(string phase)
                {
                    var screen = TargetScreen(); var actual = WindowState == WindowState.Maximized && DesktopWindowGeometry.TryReadVisibleFrame(this, out var visible) ? visible : DesktopWindowGeometry.ReadFrame(this);
                    bool contained = screen is not null && DesktopWindowGeometry.IsContained(screen.WorkingArea, actual);
                    bool fills = screen is not null && DesktopWindowGeometry.FillsArea(screen.WorkingArea, actual);
                    bool expectsMaximized = phase.StartsWith("maximized", StringComparison.Ordinal);
                    outcomes.Add(contained && (!expectsMaximized || (WindowState == WindowState.Maximized && fills)));
                    samples.Add(new
                    {
                        phase,
                        withinWorkingArea = contained,
                        fillsWorkingArea = fills,
                        windowState = WindowState.ToString(),
                        placementAdjustments = PlacementAdjustmentCount,
                        native = DesktopWindowGeometry.TryReadNativeFrame(this, out _),
                        frame = new { actual.X, actual.Y, actual.Width, actual.Height },
                        workingArea = screen?.WorkingArea.ToString(),
                        scaling = DesktopScaling,
                        renderScaling = RenderScaling
                    });
                }
                Capture("startup");
                if (Environment.GetCommandLineArgs().Contains("--exercise-restoration"))
                {
                    var startingScreen = TargetScreen();
                    WindowState = WindowState.Maximized; await Task.Delay(350); Capture("maximized");
                    WindowState = WindowState.Normal; await Task.Delay(600); Capture("restored-from-maximized");
                    WindowState = WindowState.Minimized; await Task.Delay(250);
                    WindowState = WindowState.Normal; await Task.Delay(600); Capture("restored-from-minimized");
                    foreach (var other in Screens.All.Where(s => !ReferenceEquals(s, startingScreen)).ToArray())
                    {
                        Position = new PixelPoint(other.WorkingArea.X + 64, other.WorkingArea.Y + 64);
                        await Task.Delay(500); Capture("restored-on-other-monitor");
                        WindowState = WindowState.Maximized; await Task.Delay(400); Capture("maximized");
                        WindowState = WindowState.Normal; await Task.Delay(600); Capture("restored-from-maximized-on-other-monitor");
                        WindowState = WindowState.Maximized; await Task.Delay(300);
                        Position = new PixelPoint(startingScreen!.WorkingArea.X + 64, startingScreen.WorkingArea.Y + 64);
                        await Task.Delay(700); Capture("maximized-transfer-back");
                        Position = new PixelPoint(other.WorkingArea.X + 64, other.WorkingArea.Y + 64);
                        await Task.Delay(700); Capture("maximized-transfer-other");
                        WindowState = WindowState.Normal; await Task.Delay(600);
                        int beforeMovement = PlacementAdjustmentCount;
                        var origin = new PixelPoint(startingScreen.WorkingArea.X + 64, startingScreen.WorkingArea.Y + 64);
                        var destination = new PixelPoint(other.WorkingArea.X + 64, other.WorkingArea.Y + 64);
                        for (int step = 0; step <= 30; step++)
                        {
                            Position = new PixelPoint(origin.X + (destination.X - origin.X) * step / 30, origin.Y + (destination.Y - origin.Y) * step / 30);
                            await Task.Delay(25);
                        }
                        int duringMovement = PlacementAdjustmentCount - beforeMovement;
                        await Task.Delay(800); Capture("settled-after-continuous-transfer");
                        samples.Add(new { phase = "movement-stability", adjustmentsDuringMovement = duringMovement });
                    }
                }
                await File.WriteAllTextAsync(Path.Combine(AppPaths.Data, "startup-window-bounds.json"), System.Text.Json.JsonSerializer.Serialize(new
                {
                    capturedUtc = DateTime.UtcNow,
                    withinWorkingArea = outcomes.All(x => x),
                    monitorCount = Screens.All.Count,
                    scaling = DesktopScaling,
                    samples,
                    monitors = Screens.All.Select(s => new { workingArea = s.WorkingArea.ToString(), scaling = s.Scaling }).ToArray()
                }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                File.WriteAllText(Path.Combine(AppPaths.Data, "smoke-test.txt"), $"Launched {DateTime.UtcNow:O}");
                if (Environment.GetCommandLineArgs().Contains("--exercise-close-prompt")) { await ExerciseProjectCloseAsync(); return; }
                Close();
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
    { await ViewModel.RefreshSourcesAsync(); });
    private void ClearFolderFilter(object? sender, RoutedEventArgs e) => ViewModel.ClearFolder();
    private void ClearTagFilter(object? sender, RoutedEventArgs e) => ViewModel.TagFilter = null;
    private void ClearSearch(object? sender, RoutedEventArgs e) { ViewModel.Search = ""; ViewModel.RefreshView(); this.FindControl<TextBox>("SearchBox")?.Focus(); }
    private async void RemoveFolder(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        e.Handled = true;
        if (sender is Button { DataContext: FolderItem clicked }) ViewModel.CurrentFolder = clicked;
        if (ViewModel.CurrentFolder is not { } folder) { ViewModel.Status = "Choose a source or folder in Sources & folders first."; return; }
        var scope = new PhotoFolderScope(folder.SourceId, folder.RelativePath); var photos = ViewModel.All.Where(scope.Contains).ToArray();
        if (await ProjectFolderDialogs.ConfirmRemovalAsync(this, ViewModel.ViewScope, photos.Length, photos.Count(p => p.IsSelected))) await ViewModel.RemoveFolderAsync(scope);
    });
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
    private async Task ExerciseProjectCloseAsync()
    {
        async Task<Button> WaitButton(string name)
        {
            for (int i = 0; i < 200; i++)
            {
                var button = OwnedWindows.SelectMany(w => w.GetVisualDescendants().OfType<Button>()).FirstOrDefault(b => b.Name == name);
                if (button is not null) return button;
                await Task.Delay(10);
            }
            throw new InvalidOperationException("Native close prompt did not expose " + name);
        }
        Close();
        (await WaitButton("CancelProjectClose")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(100);
        bool cancelled = IsVisible && !closing;
        Closed += (_, _) => File.WriteAllText(Path.Combine(AppPaths.Data, "close-prompt-report.json"), System.Text.Json.JsonSerializer.Serialize(new { CancelPreventedClose = cancelled, CloseAutosavedClosedWindow = true, Photos = ViewModel.All.Count }));
        Close();
        (await WaitButton("CloseAutosavedProject")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    public async Task<bool> ConfirmProjectCopyBeforeCloseAsync()
    {
        try
        {
            var choice = await ProjectCloseDialog.ShowAsync(this, ViewModel.ProjectTitle);
            if (choice == ProjectCloseChoice.Cancel) return false;
            if (choice == ProjectCloseChoice.CloseAutosaved) return true;
            var file = await StorageProvider.SaveFilePickerAsync(new() { Title = "Save transferable project copy", SuggestedFileName = ViewModel.ProjectTitle + " - copy.albumproject", DefaultExtension = "albumproject", FileTypeChoices = [Projects], ShowOverwritePrompt = true });
            if (file is null) return false;
            using (file)
            {
                if (file.TryGetLocalPath() is not { } path) { ViewModel.Status = "Choose a local folder for the project copy."; return false; }
                await ViewModel.SaveProjectCopyAsync(path, overwrite: File.Exists(path)); return true;
            }
        }
        catch (Exception ex) { ViewModel.Status = "Project copy could not be saved: " + ex.Message; return false; }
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
        await ViewModel.OpenDriveLinkAsync(request.Link);
    });

    private async void ConnectDrive(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        string configuration = ViewModel.DriveConfigurationFile;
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
            GoogleDriveService.ParseLink(input);
            id = input;
        }
        else if (input is not ("root" or "sharedWithMe")) throw new FormatException("Use a Drive folder link, root or sharedWithMe.");
        await ViewModel.AddDriveAsync(id, input == "root" ? "My Drive" : input == "sharedWithMe" ? "Shared with me" : "Drive folder");
    });
    private BestShotAnalysis? lastAnalysis;
    private Photo[] lastAnalysedPhotos = [];
    public void DisplayAnalysisResults(BestShotAnalysis result)
    {
        lastAnalysis = result; lastAnalysedPhotos = ViewModel.All.ToArray(); ViewModel.RefreshView();
        ViewModel.Status = $"{result.Groups.Count} groups · {result.Standalone.Count} standalone assessments · {result.Failures.Count} unavailable. Best choices marked on gallery thumbnails. Selections preserved.";
    }
    private void ShowAnalysisMenu(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button) return;
        var best = new MenuItem { Header = "Mark best choices on thumbnails" }; best.Click += BestShots;
        var compare = new MenuItem { Header = "Compare analysed photographs" }; compare.Click += ReviewBestShots;
        button.ContextMenu = new ContextMenu { Items = { best, compare } };
        button.ContextMenu.Open(button);
    }
    private async void ReviewBestShots(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (lastAnalysis is null || lastAnalysedPhotos.Any(p => !ViewModel.All.Contains(p))) { ViewModel.Status = "Run Best Shot Finder for this project first."; return; }
        await new BestShotWindow(ViewModel, lastAnalysis).ShowDialog(this);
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
            var results = await Task.Run(() => engine.AnalyseDetailedAsync(ViewModel.All.ToArray(), options,
                new Progress<ExportProgress>(p => ViewModel.Status = $"Analysing {p.Completed}/{p.Total}: {p.File}"), ct, ViewModel.Drive), ct);
            await ViewModel.PersistAnalysisAsync();
            DisplayAnalysisResults(results);
        });
    });
    private async void ShowImportedFolders(object? sender, RoutedEventArgs e) => await ImportedFoldersView.ShowAsync(this, ViewModel.Sources.ToArray(), ViewModel.CurrentFolder?.SourceId);
    private async void ManageCategories(object? sender, RoutedEventArgs e) => await Guard(async () =>
        await CategoryManagerDialog.ShowAsync(this, () => ViewModel.Categories.ToArray(), name => ViewModel.All.Count(p => p.Category == name), async (name, replacement) => { ViewModel.ChangeCategory(name, replacement); await ViewModel.FlushAsync(); }));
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
        var hd = new CheckBox { Name = "HdPreviewSetting", Content = "HD photo previews", IsChecked = ViewModel.Preferences.HdPreview };
        hd.IsCheckedChanged += (_, _) => ViewModel.SetHdPreview(hd.IsChecked == true);
        var projectPrompt = new CheckBox { Name = "ProjectCopyOnExitSetting", Content = "Ask to save a project copy when closing", IsChecked = ViewModel.Preferences.PromptForProjectCopyOnExit };
        projectPrompt.IsCheckedChanged += (_, _) => ViewModel.Preferences.PromptForProjectCopyOnExit = projectPrompt.IsChecked == true;
        var clear = new Button { Content = "Clear disposable thumbnail cache" };
        var updates = new Button { Name = "AppUpdatesSetting", Content = "App updates · Check or install" };
        updates.Click += async (_, _) => await UpdatesView.ShowAsync(window);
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
        close.Click += (_, _) => { ViewModel.Preferences.Workers = (int)(workers.Value ?? 2); ViewModel.Preferences.Save(); ViewModel.RefreshView(); window.Close(); };
        window.Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(28),
                Spacing = 12,
                Children =
        { new TextBlock { Text = "Settings", FontSize = 24 }, new TextBlock { Text = "Album Selector " + version, FontSize = 12, Opacity = .65 },
            new TextBlock { Text = "Appearance", FontSize = 20 }, theme, new TextBlock { Text = "Thumbnail workers (applies on next launch)" }, workers,
            hd, new TextBlock { Text = "HD: original-derived previews up to 4,096 pixels. Turn off for 1,280-pixel previews with lower memory use. Previews load on demand; Drive thumbnails are shown only while the sharper image loads.", FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, clear, projectPrompt, disconnect, backup, relocate,
            updates,
            technical, close }
            }
        };
        await window.ShowDialog(this);
    }
    private async void AppUpdatesClick(object? sender, RoutedEventArgs e) => await UpdatesView.ShowAsync(this);
    private async Task CheckStartupUpdateAsync()
    {
        try
        {
            var preferences = UpdatePreferences.Load();
            if (!File.Exists(Path.Combine(AppPaths.Data, "updates.json")) && !string.IsNullOrWhiteSpace(ViewModel.Preferences.UpdateRepository))
            { preferences.Repository = ViewModel.Preferences.UpdateRepository; preferences.IncludePrereleases = ViewModel.Preferences.BetaUpdates; preferences.Save(); }
            var available = await UpdatePreferences.CheckAtStartupAsync();
            if (available is not null) { var button = this.FindControl<Button>("AppUpdateButton")!; button.Content = "Update " + available.Version; button.IsVisible = true; }
        }
        catch (Exception e) when (e is HttpRequestException or IOException or ArgumentException or TaskCanceledException or System.Text.Json.JsonException) { /* Manual update checks explain errors; startup stays usable offline. */ }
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
                case Key.X: if (ViewModel.Current is { } x) x.IsSelected = false; break;
                case Key.P: if (ViewModel.Current is { } p) p.IsSelected = true; break;
                case >= Key.D0 and <= Key.D5: if (ViewModel.Current is { } r) r.Rating = e.Key - Key.D0; break;
                case Key.F5: RefreshSources(null, e); break;
                case Key.F11: WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen; break;
                default: return;
            }
        e.Handled = true;
    }
}
