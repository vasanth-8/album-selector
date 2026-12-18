using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Input.GestureRecognizers;
using Avalonia.Input;
using AlbumSelector.ExportUI;
using Avalonia.VisualTree;
using System.ComponentModel;

namespace AlbumSelector.Mobile;

public partial class MobileView : UserControl
{
    private MobileWorkspace Vm => (MobileWorkspace)DataContext!;
    private CopyConflictOptions? copyOptions;
    private bool syncingFilmstrip;
    private bool checkedUpdates;
    private MobilePreview? largePreview;
    private void LargePreviewClick(object? sender, RoutedEventArgs e)
    {
        if (largePreview is not null || Vm.Current is null) return;
        var root = (Grid)Content!;
        largePreview = new MobilePreview(Vm, () => { if (largePreview is null) return; root.Children.Remove(largePreview); largePreview.Dispose(); largePreview = null; });
        Grid.SetRowSpan(largePreview, 5); root.Children.Add(largePreview);
    }
    private void UpdateFilmstrip()
    {
        var strip = this.FindControl<ListBox>("PreviewFilmstrip")!;
        if (ReferenceEquals(strip.SelectedItem, Vm.Current)) return;
        syncingFilmstrip = true;
        try { strip.SelectedItem = Vm.Current; if (Vm.Current is not null) strip.ScrollIntoView(Vm.Current); }
        finally { syncingFilmstrip = false; }
    }
    private void ReviewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MobileWorkspace.Current)) return;
        this.FindControl<PhotoViewport>("MainPreview")!.Fit(); UpdateFilmstrip();
        Avalonia.Threading.Dispatcher.UIThread.Post(() => this.FindControl<ScrollViewer>("Details")!.Offset = default, Avalonia.Threading.DispatcherPriority.Background);
    }
    public MobileView()
    {
        AvaloniaXamlLoader.Load(this);
        var preview = this.FindControl<PhotoViewport>("MainPreview")!;
        var zoom = this.FindControl<Slider>("Zoom")!;
        var strip = this.FindControl<ListBox>("PreviewFilmstrip")!;
        strip.SelectionChanged += (_, _) => { if (!syncingFilmstrip && !Vm.IsRefreshingView && strip.SelectedItem is Photo photo) Vm.Current = photo; };
        FilmstripInput.Attach(strip, photo => Vm.Current = photo, () => Vm.IsRefreshingView);
        preview.ZoomChanged += () => zoom.Value = preview.Zoom; zoom.ValueChanged += (_, _) => { if (Math.Abs(preview.Zoom - zoom.Value) > .001) preview.ZoomAt(zoom.Value, new Point(preview.Scroll.Bounds.Width / 2, preview.Scroll.Bounds.Height / 2)); };


        preview.EnableSwipeNavigation(delta => Vm.Navigate(delta));
        AttachedToVisualTree += async (_, _) => { Vm.PropertyChanged += ReviewModelChanged; Vm.ViewRefreshed += UpdateFilmstrip; await Guard(Vm.InitializeAsync); UpdateFilmstrip(); if (!checkedUpdates && (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())) { checkedUpdates = true; _ = CheckStartupUpdateAsync(); } };
        DetachedFromVisualTree += (_, _) => { Vm.PropertyChanged -= ReviewModelChanged; Vm.ViewRefreshed -= UpdateFilmstrip; largePreview?.Dispose(); largePreview = null; };
        SizeChanged += (_, e) =>
        {
            var grid = this.FindControl<Grid>("ContentGrid")!; var details = this.FindControl<ScrollViewer>("Details")!;
            bool tablet = e.NewSize.Width >= 760;
            grid.ColumnDefinitions = new ColumnDefinitions(tablet ? "*,*" : "*");
            Grid.SetColumn(details, tablet ? 1 : 0); Grid.SetRow(details, tablet ? 0 : 1);
            details.MaxHeight = tablet ? double.PositiveInfinity : Math.Clamp(e.NewSize.Height * 0.45, 160, 280);
        };
    }
    private async Task Guard(Func<Task> action)
    {
        try { await action(); }
        catch (Exception e) { Vm.Status = e is UnauthorizedAccessException ? "Photo access was revoked. Choose the photographs again." : e.Message; }
    }
    private void PreviousClick(object? sender, RoutedEventArgs e) => Vm.Navigate(-1);
    private void NextClick(object? sender, RoutedEventArgs e) => Vm.Navigate(1);
    private void FitClick(object? sender, RoutedEventArgs e) => this.FindControl<PhotoViewport>("MainPreview")!.Fit();
    private async void ImportClick(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        var top = TopLevel.GetTopLevel(this)!;
        var files = await top.StorageProvider.OpenFilePickerAsync(new()
        {
            Title = "Choose photographs",
            AllowMultiple = true,
            FileTypeFilter = [FilePickerFileTypes.ImageAll]
        });
        if (files.Count == 0) return;
        await Vm.ImportBatchAsync(async ct =>
        {
            foreach (var file in files)
            {
                using (file)
                {
                    var properties = await file.GetBasicPropertiesAsync();
                    await Vm.ImportAsync(new(PhotoReferenceKind.ContentUri, file.Path.ToString(), file.Name, (long?)properties.Size),
                        _ => file.OpenReadAsync(), ct);
                }
            }
            Vm.Status = "Imported byte copies into private app storage. Deleting the app removes these copies; source originals are preserved.";
        });
    });
    private async Task ImportFolderAsync()
    {
        var provider = TopLevel.GetTopLevel(this)!.StorageProvider;
        if (!provider.CanPickFolder) { Vm.Status = "This photo provider supports individual photographs only. Use Import photos or a Drive folder link."; return; }
        var folders = await provider.OpenFolderPickerAsync(new() { Title = "Import photograph folders", AllowMultiple = true });
        await Vm.ImportBatchAsync(async ct =>
        {
            foreach (var folder in folders)
            {
                using (folder)
                {
                    var id = "mobile-folder:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(folder.Path.ToString())));
                    var source = new PhotoSource(id, folder.Name, folder.Path.ToString(), "mobile-folder");
                    await Walk(folder, "", 0);
                    async Task Walk(IStorageFolder current, string prefix, int depth)
                    {
                        if (depth > 64) throw new IOException("The folder hierarchy exceeds 64 levels.");
                        await foreach (var item in current.GetItemsAsync().WithCancellation(ct))
                        {
                            using (item)
                            {
                                string relative = prefix + item.Name;
                                if (item is IStorageFolder child) await Walk(child, relative + "/", depth + 1);
                                else if (item is IStorageFile file && LocalPhotoSource.Extensions.Contains(Path.GetExtension(file.Name).ToLowerInvariant()))
                                {
                                    Vm.Status = "Importing " + relative;
                                    var properties = await file.GetBasicPropertiesAsync();
                                    await Vm.ImportAsync(new(PhotoReferenceKind.ContentUri, file.Path.ToString(), file.Name, (long?)properties.Size), _ => file.OpenReadAsync(), ct, source, relative);
                                }
                            }
                        }
                    }
                }
            }
            if (folders.Count > 0) Vm.Status = "Folders imported. Category exports retain their original folder hierarchy. Originals remain unchanged.";
        });
    }
    private async void OpenDriveClick(object? sender, RoutedEventArgs e) => await Guard(async () =>
    {
        var link = new TextBox { PlaceholderText = "Paste a Google Drive photograph or folder link" };
        var key = new TextBox { PlaceholderText = "Optional public-access API key", PasswordChar = '●' };
        var remember = new CheckBox { Content = "Remember API key on this device" };
        var open = new Button { Content = "Open link", MinHeight = 48 }; var cancel = new Button { Content = "Cancel", MinHeight = 48 };
        var error = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var panel = new StackPanel
        {
            Spacing = 10,
            Children = { new TextBlock { Text = "Open Drive link", FontSize = 22 },
            new TextBlock { Text = "Paste a sharing link. Google will ask you to sign in if needed. Your originals stay in Drive.", TextWrapping = Avalonia.Media.TextWrapping.Wrap }, link,
            new Expander { Header = "Connection settings", Content = new StackPanel { Children = { key, remember } } }, error, open, cancel }
        };
        var input = await CopyConflictDialogs.ShowAsync<string?>(this, panel, done =>
        {
            cancel.Click += (_, _) => done(null);
            open.Click += (_, _) => { try { GoogleDriveService.ParseLink(link.Text?.Trim() ?? ""); GoogleDriveService.ValidatePublicApiKey(key.Text); done(link.Text!.Trim()); } catch (FormatException ex) { error.Text = ex.Message; } };
        }, "Open Drive link");
        if (input is null) return;
        if (!string.IsNullOrWhiteSpace(key.Text)) { Vm.Drive.PublicApiKey = key.Text.Trim(); if (remember.IsChecked == true) await File.WriteAllTextAsync(Path.Combine(AppPaths.Data, "drive-public.json"), System.Text.Json.JsonSerializer.Serialize(new { ApiKey = key.Text.Trim() })); }
        await Vm.OpenDriveLinkAsync(input);
    });
    private async Task<string?> TextInputAsync(string title)
    {
        var input = new TextBox { PlaceholderText = title }; var ok = new Button { Content = "Apply", MinHeight = 48 }; var cancel = new Button { Content = "Cancel", MinHeight = 48 };
        return await CopyConflictDialogs.ShowAsync<string?>(this, new StackPanel { Spacing = 12, Children = { new TextBlock { Text = title, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, input, ok, cancel } }, done =>
        { ok.Click += (_, _) => done(input.Text?.Trim()); cancel.Click += (_, _) => done(null); }, title);
    }
    private async Task ShowImportedFoldersAsync() => await ImportedFoldersView.ShowAsync(this, await Vm.ReadImportedSourcesAsync(), Vm.CurrentFolder?.SourceId);
    private async Task ChooseFilterAsync(bool source)
    {
        if (source)
        {
            var folders = Vm.AvailableFolders();
            var labels = new[] { "All sources and folders" }.Concat(folders.Select(Vm.FolderLabel)).ToArray();
            var choices = new ListBox { ItemsSource = labels, Height = 320, ItemTemplate = new FuncDataTemplate<string>((label, _) => new TextBlock { Text = label, TextWrapping = Avalonia.Media.TextWrapping.Wrap }) };
            var locations = new Button { Name = "ImportedFoldersButton", Content = "Imported folders / locations", MinHeight = 40 };
            var relink = new Button { Name = "RelinkSourceFolderButton", Content = "Relink source folder", IsEnabled = Vm.CurrentFolder is not null, MinHeight = 40 };
            var remove = new Button { Content = "Remove current folder from project", IsEnabled = Vm.CurrentFolder is not null, MinHeight = 40 };
            int? index = await CopyConflictDialogs.ShowAsync<int?>(this, new StackPanel { Spacing = 10, Children = { choices, locations, relink, remove } }, done =>
            { choices.SelectionChanged += (_, _) => done(choices.SelectedIndex); remove.Click += (_, _) => done(-2); locations.Click += (_, _) => done(-3); relink.Click += (_, _) => done(-4); }, "Sources and folders");
            if (index == -4) { await RelinkSourceFolderAsync(); return; }
            if (index == -3) { await ShowImportedFoldersAsync(); return; }
            if (index == -2) { await RemoveFolderAsync(); return; }
            if (index is >= 0 && index <= folders.Count) Vm.CurrentFolder = index == 0 ? null : folders[index.Value - 1];
            return;
        }
        var values = Vm.Photos.Select(p => p.Category).Where(s => s.Length > 0).Distinct().Order().ToArray();
        var list = new ListBox { ItemsSource = new[] { "All" }.Concat(values), Height = 320 };
        string? value = await CopyConflictDialogs.ShowAsync<string?>(this, list, done => list.SelectionChanged += (_, _) => { if (list.SelectedItem is string text) done(text); }, source ? "Filter by source" : "Filter by category");
        if (value is null) return;
        Vm.CategoryFilter = value == "All" ? null : value;
    }
    private async Task RelinkSourceFolderAsync()
    {
        if (Vm.CurrentFolder is not { } scope) { Vm.Status = "Select the saved source in Sources first, then choose Relink source folder."; return; }
        var source = (await Vm.ReadImportedSourcesAsync()).Single(s => s.Id == scope.SourceId);
        if (source.Kind.StartsWith("drive", StringComparison.Ordinal)) { Vm.Status = "Reconnect this Drive source through Google Drive."; return; }
        var provider = TopLevel.GetTopLevel(this)!.StorageProvider;
        if (!provider.CanPickFolder) { Vm.Status = "This device does not provide folder access. Choose a document provider that supports folders."; return; }
        var folders = await provider.OpenFolderPickerAsync(new() { Title = "Choose the new root for " + source.Name, AllowMultiple = false });
        if (folders.FirstOrDefault() is not { } folder) return;
        using (folder)
        {
            var handles = new List<IStorageFile>(); var files = new List<RelinkFile>();
            try
            {
                Vm.Status = "Checking saved folder paths…";
                await Walk(folder, "", 0);
                var plan = await Vm.PlanSourceRelinkAsync(scope.SourceId, files);
                if (plan.Matches.Count == 0) { Vm.Status = plan.Summary + " Choose the equivalent original root and retain the relative subfolders."; return; }
                bool confirmed = await SourceRelinkReviewView.ShowAsync(this, plan);
                if (confirmed) { try { await Vm.RelinkSourceAsync(plan, folder.Path.ToString()); } catch (OperationCanceledException) { } }
                async Task Walk(IStorageFolder current, string prefix, int depth)
                {
                    if (depth > 64) throw new IOException("Folder hierarchy exceeds 64 levels.");
                    await foreach (var item in current.GetItemsAsync())
                    {
                        if (item is IStorageFolder child) { using (child) await Walk(child, prefix + child.Name + "/", depth + 1); }
                        else if (item is IStorageFile file && LocalPhotoSource.Extensions.Contains(Path.GetExtension(file.Name)))
                        {
                            if (handles.Count >= 100_000) { file.Dispose(); throw new IOException("Folder exceeds the 100,000-file relink limit."); }
                            handles.Add(file);
                            files.Add(new(prefix + file.Name, new(PhotoReferenceKind.ContentUri, file.Path.ToString(), file.Name), _ => file.OpenReadAsync()));
                        }
                        else item.Dispose();
                    }
                }
            }
            finally { foreach (var file in handles) file.Dispose(); }
        }
    }
    private async Task RemoveFolderAsync()
    {
        if (Vm.CurrentFolder is not { } scope) { Vm.Status = "Choose a source or folder using Sources first."; return; }
        var photos = Vm.Photos.Where(scope.Contains).ToArray();
        if (await ProjectFolderDialogs.ConfirmRemovalAsync(this, Vm.FolderLabel(scope), photos.Length, photos.Count(p => p.IsSelected))) await Vm.RemoveFolderAsync(scope);
    }
    private async Task OpenProjectFileAsync()
    {
        var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new() { Title = "Open Album Selector project", AllowMultiple = false });
        if (files.Count == 0) return;
        string path = Path.Combine(AppPaths.Data, "Projects", CategoryMapper.SafeSegment(Path.GetFileNameWithoutExtension(files[0].Name)) + ".albumproject"); Directory.CreateDirectory(Path.GetDirectoryName(path)!); path = ExportService.UniquePath(path);
        using var file = files[0]; await using (var input = await file.OpenReadAsync()) await using (var output = File.Create(path)) await input.CopyToAsync(output);
        await Vm.OpenProjectAsync(path);
    }
    private async Task BackupProjectFileAsync()
    {
        var file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new() { Title = "Save project backup", SuggestedFileName = "Album-backup.albumproject", DefaultExtension = "albumproject" });
        if (file is null) return;
        string temp = Path.Combine(AppPaths.Cache, Guid.NewGuid().ToString("N") + ".albumproject");
        try { await Vm.BackupProjectAsync(temp); using (file) { await using var input = File.OpenRead(temp); await using var output = await file.OpenWriteAsync(); await ExportService.ReplaceStreamContentsAsync(input, output); } }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    private void GalleryClick(object? sender, RoutedEventArgs e) { Vm.Current = null; Vm.Section = "Gallery"; Vm.Refresh(); }
    private void SelectedClick(object? sender, RoutedEventArgs e) { Vm.Current = null; Vm.Section = "Selected"; Vm.Refresh(); }
    private async void SourcesClick(object? sender, RoutedEventArgs e) => await Guard(() => ChooseFilterAsync(true));
    private async void AnalyseClick(object? sender, RoutedEventArgs e) => await Guard(Vm.AnalyseAsync);
    private async void CompareClick(object? sender, RoutedEventArgs e) => await Guard(async () => { await Vm.PinComparisonAsync(); Vm.Navigate(1); });
    private void RecommendClick(object? sender, RoutedEventArgs e)
    {
        if (Vm.Current is not { } p) return;
        p.BestShotOverride = !p.BestShotOverride;
        if (p.BestShotOverride)
            foreach (var other in ThumbnailStatus.RecommendationGroups(Vm.Photos).Single(g => g.Contains(p)).Where(other => other != p)) other.BestShotOverride = false;
        Vm.Refresh(); Vm.Status = p.BestShotOverride ? "Manual recommendation marked on the thumbnail." : "Manual recommendation cleared.";
    }
    private void KeepClick(object? sender, RoutedEventArgs e) { if (Vm.Current is { } p) p.IsSelected = !p.IsSelected; }
    private Task ManageCategoriesAsync() => CategoryManagerDialog.ShowAsync(this, () => Vm.CategorySuggestions, name => Vm.Photos.Count(p => p.Category == name), async (name, replacement) => await Vm.ChangeCategoryAsync(name, replacement));
    private async void ManageCategoriesClick(object? sender, RoutedEventArgs e) => await Guard(ManageCategoriesAsync);
    private void FilterTagClick(object? sender, TagClickedEventArgs e) => Vm.ToggleTagFilter(e.Tag);
    private void ClearTagFilterClick(object? sender, RoutedEventArgs e) => Vm.TagFilter = null;
    private void ClearSearchClick(object? sender, RoutedEventArgs e) { Vm.Search = ""; this.FindControl<TextBox>("SearchBox")?.Focus(); }
    private async Task FilterTagsAsync()
    {
        var tags = Vm.Tags; var choices = new ListBox { ItemsSource = new[] { "All tags (no filter)" }.Concat(tags).ToArray(), MaxHeight = 320 };
        int? chosen = await CopyConflictDialogs.ShowAsync<int?>(this, choices, done => choices.SelectionChanged += (_, _) => done(choices.SelectedIndex), "Filter by tag");
        if (chosen is >= 0) Vm.TagFilter = chosen == 0 ? null : tags[chosen.Value - 1];
    }
    private async void RecentProjectsClick(object? sender, RoutedEventArgs e) => await Guard(ShowRecentProjectsAsync);
    private async Task ShowRecentProjectsAsync()
    {
        var choice = await RecentProjectsView.ShowAsync(this, await Vm.ReadRecentProjectsAsync());
        if (choice is not null) await Vm.OpenProjectAsync(choice.Path);
    }
    private void MoreClick(object? sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        void Item(string title, Func<Task> action, MenuItem? group = null)
        { var item = new MenuItem { Header = title, MinHeight = 48 }; item.Click += async (_, _) => await Guard(action); if (group is null) menu.Items.Add(item); else group.Items.Add(item); }
        MenuItem Group(string title, MenuItem? parent = null) { var group = new MenuItem { Header = title, MinHeight = 48 }; if (parent is null) menu.Items.Add(group); else parent.Items.Add(group); return group; }
        var sources = Group("Sources and filters");
        Item("Imported folders / locations", ShowImportedFoldersAsync, sources);
        Item("Refresh Drive sources", Vm.RefreshDriveAsync, sources);
        Item("Relink source folder", RelinkSourceFolderAsync, sources);
        Item("Import local folder", ImportFolderAsync, sources);
        Item("Remove current folder from project", RemoveFolderAsync, sources);
        if (Vm.Busy) Item("Cancel current task", () => { Vm.CancelCurrentTask(); return Task.CompletedTask; });
        var project = Group("Projects"); Item("New project", Vm.NewProjectAsync, project); Item("Open project", OpenProjectFileAsync, project); Item("Save project / backup", BackupProjectFileAsync, project);
        Item("Recent projects", ShowRecentProjectsAsync, project);
        var selection = Group("Selection and review");
        Item("Manage categories", ManageCategoriesAsync, selection);
        Item("Select all visible", () => Vm.BulkReviewAsync(Vm.Visible, p => p.IsSelected = true), selection);
        Item("Clear visible selection", () => Vm.BulkReviewAsync(Vm.Visible, p => p.IsSelected = false), selection);
        Item("Invert visible selection", () => Vm.BulkReviewAsync(Vm.Visible, p => p.IsSelected = !p.IsSelected), selection);
        Item("Undo", Vm.UndoAsync, selection); Item("Redo", Vm.RedoAsync, selection);
        Item("Assign category to selected", async () => { var category = await TextInputAsync("Category name"); if (category is not null) await Vm.BulkReviewAsync(Vm.Photos.Where(p => p.IsSelected), p => p.Category = category); }, selection);
        Item("Filter by category", () => ChooseFilterAsync(false), sources); Item("Sources and folders", () => ChooseFilterAsync(true), sources);
        Item("Filter by tag", FilterTagsAsync, sources);
        var library = Group("Library view");
        foreach (string section in new[] { "Gallery", "Selected", "Unselected", "Favourites", "1+ stars", "2+ stars", "3+ stars", "4+ stars", "5 stars" }) Item(section, () => { Vm.Section = section; return Task.CompletedTask; }, library);
        var sorting = Group("Sort photographs");
        foreach (string order in new[] { "Filename", "Capture date", "Modified date", "Rating", "Quality", "Size", "Selection order", "Category" }) Item(order, () => { Vm.Sort = order; return Task.CompletedTask; }, sorting);
        Item("Reverse sort order", () => { Vm.Descending = !Vm.Descending; return Task.CompletedTask; }, sorting);
        var settings = Group("Settings");
        Item("App updates", () => UpdatesView.ShowAsync(this), settings);
        var hdPreview = new MenuItem { Header = "HD photo previews", ToggleType = MenuItemToggleType.CheckBox, IsChecked = Vm.HdPreview, MinHeight = 48 };
        ToolTip.SetTip(hdPreview, "Turn off for 1,280-pixel previews with lower memory use.");
        hdPreview.Click += (_, _) => { Vm.HdPreview = !Vm.HdPreview; hdPreview.IsChecked = Vm.HdPreview; }; settings.Items.Add(hdPreview);
        var appearance = Group("Appearance", settings);
        foreach (string theme in new[] { "System", "Light", "Dark" }) Item("Theme: " + theme, () => { MobileApp.SetTheme(theme); return Task.CompletedTask; }, appearance);
        var analysis = Group("Analysis");
        foreach (var mode in Enum.GetValues<AnalysisMode>()) Item("Analysis: " + mode, () => { Vm.Mode = mode; Vm.SavePreferences(); Vm.Status = "Analysis mode: " + mode; return Task.CompletedTask; }, analysis);
        Item("Configure quality weights", () => { ShowWeights(); return Task.CompletedTask; }, analysis);
        var performance = Group("Performance", settings);
        foreach (var preset in Enum.GetValues<ResourcePreset>()) Item("Performance: " + preset, () => { Vm.Policy = Vm.Policy with { Preset = preset }; Vm.SavePreferences(); return Task.CompletedTask; }, performance);
        Item("Toggle analysis only while charging", () => { Vm.Policy = Vm.Policy with { ChargingOnly = !Vm.Policy.ChargingOnly }; Vm.SavePreferences(); Vm.Status = "Analysis only while charging: " + Vm.Policy.ChargingOnly; return Task.CompletedTask; }, performance);
        var exports = Group("Export selected");
        Item("Copy conflict settings and presets", async () => { var options = await CopyConflictDialogs.ConfigureAsync(this); if (options is not null) copyOptions = options; }, exports);
        foreach (string format in new[] { "csv", "txt", "json", "xlsx", "pdf" }) Item("Export selected: " + format, () => ExportAsync(format), exports);
        Item("Export selected originals as ZIP", ExportOriginalsAsync, exports);
        Item("Preview original ZIP filenames", () => ExportOriginalsAsync(true), exports);
        var projects = Group("Review snapshots", project);
        Item("Export review snapshot", ExportSnapshotAsync, projects);
        Item("Import reviews (preserve existing)", ImportSnapshotAsync, projects);
        Item("Pause analysis", () => { Vm.Suspend(); return Task.CompletedTask; }, analysis);
        Item("Privacy", () => { Vm.Status = "AI analysis runs on this device. Drive requests go to Google only when using Drive. No analytics or ads. Imports are private copies; reviews autosave locally. Google access tokens stay in memory."; return Task.CompletedTask; }, settings);
        menu.Open(this);
    }
    private async void AppUpdatesClick(object? sender, RoutedEventArgs e) => await UpdatesView.ShowAsync(this);
    private async Task CheckStartupUpdateAsync()
    {
        try
        {
            var available = await UpdatePreferences.CheckAtStartupAsync();
            if (available is not null) { var button = this.FindControl<Button>("AppUpdateButton")!; button.Content = "Update " + available.Version; button.IsVisible = true; }
        }
        catch (Exception e) when (e is HttpRequestException or IOException or ArgumentException or TaskCanceledException or System.Text.Json.JsonException) { }
    }
    private void ShowWeights()
    {
        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "Quality weights", FontSize = 22 });
        panel.Children.Add(new TextBlock { Text = "Unavailable metrics are excluded and the remaining weights normalize to 100.", TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = "Similar-shot time window (seconds)" });
        var moment = new NumericUpDown { Minimum = 0, Maximum = 86400, Value = (decimal)Vm.AnalysisOptions.MomentSeconds };
        moment.ValueChanged += (_, _) => { Vm.AnalysisOptions.MomentSeconds = (double)(moment.Value ?? 120); Vm.SavePreferences(); };
        panel.Children.Add(moment);
        foreach (var metric in Enum.GetValues<QualityMetric>())
        {
            panel.Children.Add(new TextBlock { Text = metric.ToString() });
            var weight = new NumericUpDown { Minimum = 0, Maximum = 1000, Value = (decimal)Vm.AnalysisOptions.Weights.GetValueOrDefault(metric) };
            weight.ValueChanged += (_, _) => { Vm.AnalysisOptions.Weights[metric] = (double)(weight.Value ?? 0); Vm.SavePreferences(); };
            panel.Children.Add(weight);
        }
        var popup = new Flyout { Content = new ScrollViewer { Content = panel, MaxHeight = 450, MaxWidth = 340 } };
        popup.ShowAt(this);
    }
    private async Task ExportAsync(string format)
    {
        var settings = await ChooseExportSettingsAsync(format);
        if (settings is null) return;
        string temp = Path.Combine(AppPaths.PhysicalDirectory(AppPaths.Cache), Guid.NewGuid().ToString("N") + "." + format);
        try
        {
            await new ExportService().FilenameListAsync(temp, Vm.Photos.Where(p => p.IsSelected).ToArray(), settings.Options, includeMetadata: settings.Details.IsChecked == true);
            string mime = format switch { "csv" => "text/csv", "txt" => "text/plain", "json" => "application/json", "pdf" => "application/pdf", _ => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" };
            var file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new()
            {
                Title = "Export selected filenames",
                ShowOverwritePrompt = true,
                SuggestedFileName = "AlbumSelection",
                DefaultExtension = format,
                FileTypeChoices = [new FilePickerFileType(format.ToUpperInvariant()) { Patterns = ["*." + format], MimeTypes = [mime] }]
            });
            if (file is null) return;
            using (file)
            {
                await using var input = File.OpenRead(temp); await using var output = await file.OpenWriteAsync();
                await ExportService.ReplaceStreamContentsAsync(input, output); Vm.Status = "Export saved.";
            }
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    private async Task ExportSnapshotAsync()
    {
        var file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new() { SuggestedFileName = "AlbumReviews", DefaultExtension = "json", ShowOverwritePrompt = true });
        if (file is null) return;
        using (file) { await using var output = await file.OpenWriteAsync(); if (output.CanSeek) { output.Position = 0; output.SetLength(0); } await ReviewSnapshotService.WriteAsync(output, Vm.Photos); }
        Vm.Status = "Metadata snapshot exported without paths, credentials, originals or face data.";
    }
    private Task ExportOriginalsAsync() => ExportOriginalsAsync(false);
    private Task<ExportGroupingControl?> ChooseExportSettingsAsync(string format)
    {
        var settings = new ExportGroupingControl(format) { MaxWidth = Math.Min(640, Math.Max(1, TopLevel.GetTopLevel(this)!.Bounds.Width - 80)) };
        var continueButton = new Button { Content = "Continue", MinHeight = 48 };
        var cancelButton = new Button { Content = "Cancel", MinHeight = 48 };
        settings.Children.Add(continueButton); settings.Children.Add(cancelButton);
        return CopyConflictDialogs.ShowAsync<ExportGroupingControl?>(this, settings, done =>
        {
            continueButton.Click += (_, _) => done(settings);
            cancelButton.Click += (_, _) => done(null);
        }, "Export options");
    }
    private async Task ExportOriginalsAsync(bool forcePreview)
    {
        var photos = Vm.Photos.Where(p => p.IsSelected).ToArray();
        if (photos.Length == 0) { Vm.Status = "Keep at least one photograph before exporting originals."; return; }
        var settings = await ChooseExportSettingsAsync("zip");
        if (settings is null) return;
        var categories = settings.Options; // Snapshot UI state before the background planner runs.
        var originalSource = new OriginalPhotoSource(Vm.Drive);
        var snapshot = photos.Select(p => CopySource.From(p).ToPhoto()).ToArray();
        Task<CopyExportPlan> Plan(CopyConflictOptions options, IReadOnlyDictionary<string, CopyConflictOverride>? overrides = null) =>
            Task.Run(() => CopyExportPlanner.PlanAsync("Photos", snapshot, categories, options, overrides, remote: originalSource, archive: true));
        var plan = await Plan(copyOptions ?? CopyExportPreferences.Load().Defaults);
        if (forcePreview || plan.RequiresReview)
        {
            var reviewed = await CopyConflictDialogs.ReviewAsync(this, plan, (options, overrides) => Plan(options, overrides));
            if (reviewed is null) { Vm.Status = "Original export cancelled before copying."; return; }
            plan = reviewed;
        }
        var file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new() { SuggestedFileName = "AlbumOriginals", DefaultExtension = "zip", ShowOverwritePrompt = true });
        if (file is null) return;
        using (file)
        {
            await using var output = await file.OpenWriteAsync();
            if (output.CanSeek) { output.Position = 0; output.SetLength(0); }
            var report = await OriginalZipExporter.ExportPlannedAsync(output, plan, originalSource, (entry, _) => CopyConflictDialogs.AskAsync(this, entry));
            Vm.Status = report.Summary + " Manifest is inside the ZIP.";
        }
    }
    private async Task ImportSnapshotAsync()
    {
        var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new() { AllowMultiple = false });
        if (files.Count == 0) return;
        using var file = files[0]; await using var input = await file.OpenReadAsync();
        var snapshot = await ReviewSnapshotService.ReadAsync(input);
        int count = await Vm.ApplySnapshotAsync(snapshot);
        Vm.Status = $"Applied {count} matching reviews. Existing reviews and unmatched photographs preserved.";
    }
}
