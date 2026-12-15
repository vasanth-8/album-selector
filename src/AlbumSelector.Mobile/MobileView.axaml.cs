using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Input.GestureRecognizers;
using Avalonia.Input;
using AlbumSelector.ExportUI;

namespace AlbumSelector.Mobile;

public partial class MobileView : UserControl
{
    private MobileWorkspace Vm => (MobileWorkspace)DataContext!;
    private CopyConflictOptions? copyOptions;
    public MobileView()
    {
        AvaloniaXamlLoader.Load(this);
        var preview = this.FindControl<Image>("MainPreview")!;
        var zoom = this.FindControl<Slider>("Zoom")!;
        preview.DoubleTapped += (_, _) => zoom.Value = zoom.Value > 1 ? 1 : 2;
        preview.GestureRecognizers.Add(new PinchGestureRecognizer());
        preview.Pinch += (_, e) => zoom.Value = Math.Clamp(e.Scale, 1, 5);
        preview.GestureRecognizers.Add(new SwipeGestureRecognizer { CanHorizontallySwipe = true });
        preview.SwipeGestureEnded += (_, e) =>
        {
            if (zoom.Value > 1 || Vm.Current is null) return;
            int index = Vm.Visible.IndexOf(Vm.Current);
            Vm.Current = Vm.Visible[Math.Clamp(index + (e.Velocity.X < 0 ? 1 : -1), 0, Vm.Visible.Count - 1)];
        };
        AttachedToVisualTree += async (_, _) => await Guard(Vm.InitializeAsync);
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
        foreach (var file in files)
        {
            using (file)
            {
                var properties = await file.GetBasicPropertiesAsync();
                await Vm.ImportAsync(new(PhotoReferenceKind.ContentUri, file.Path.ToString(), file.Name, (long?)properties.Size),
                    _ => file.OpenReadAsync(), CancellationToken.None);
            }
        }
        Vm.Status = "Imported byte copies into private app storage. Deleting the app removes these copies; source originals are preserved.";
    });
    private void GalleryClick(object? sender, RoutedEventArgs e) { Vm.Current = null; Vm.Section = "Gallery"; Vm.Refresh(); }
    private void SelectedClick(object? sender, RoutedEventArgs e) { Vm.Current = null; Vm.Section = "Selected"; Vm.Refresh(); }
    private async void AnalyseClick(object? sender, RoutedEventArgs e) => await Guard(Vm.AnalyseAsync);
    private async void CompareClick(object? sender, RoutedEventArgs e) => await Guard(Vm.PinComparisonAsync);
    private void RecommendClick(object? sender, RoutedEventArgs e)
    {
        if (Vm.Current is not { } p) return;
        p.BestShotOverride = !p.BestShotOverride;
        if (p.BestShotOverride && p.SimilarGroup is not null)
            foreach (var other in Vm.Photos.Where(other => other != p && other.SimilarGroup == p.SimilarGroup)) other.BestShotOverride = false;
        Vm.Refresh(); Vm.Status = p.BestShotOverride ? "Manual recommendation marked on the thumbnail." : "Manual recommendation cleared.";
    }
    private void KeepClick(object? sender, RoutedEventArgs e) { if (Vm.Current is { } p) p.IsSelected = !p.IsSelected; }
    private void MoreClick(object? sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        void Item(string title, Func<Task> action, MenuItem? group = null)
        { var item = new MenuItem { Header = title, MinHeight = 48 }; item.Click += async (_, _) => await Guard(action); if (group is null) menu.Items.Add(item); else group.Items.Add(item); }
        MenuItem Group(string title) { var group = new MenuItem { Header = title, MinHeight = 48 }; menu.Items.Add(group); return group; }
        var appearance = Group("Appearance");
        foreach (string theme in new[] { "System", "Light", "Dark" }) Item("Theme: " + theme, () => { MobileApp.SetTheme(theme); return Task.CompletedTask; }, appearance);
        var analysis = Group("Analysis mode");
        foreach (var mode in Enum.GetValues<AnalysisMode>()) Item("Analysis: " + mode, () => { Vm.Mode = mode; Vm.SavePreferences(); Vm.Status = "Analysis mode: " + mode; return Task.CompletedTask; }, analysis);
        Item("Configure quality weights", () => { ShowWeights(); return Task.CompletedTask; });
        Item("Find duplicates", Vm.FindDuplicatesAsync);
        var performance = Group("Performance");
        foreach (var preset in Enum.GetValues<ResourcePreset>()) Item("Performance: " + preset, () => { Vm.Policy = Vm.Policy with { Preset = preset }; Vm.SavePreferences(); return Task.CompletedTask; }, performance);
        Item("Toggle analysis only while charging", () => { Vm.Policy = Vm.Policy with { ChargingOnly = !Vm.Policy.ChargingOnly }; Vm.SavePreferences(); Vm.Status = "Analysis only while charging: " + Vm.Policy.ChargingOnly; return Task.CompletedTask; }, performance);
        var exports = Group("Export selected");
        Item("Copy conflict settings and presets", async () => { var options = await CopyConflictDialogs.ConfigureAsync(this); if (options is not null) copyOptions = options; }, exports);
        foreach (string format in new[] { "csv", "txt", "json", "xlsx", "pdf" }) Item("Export selected: " + format, () => ExportAsync(format), exports);
        Item("Export selected originals as ZIP", ExportOriginalsAsync, exports);
        Item("Preview original ZIP filenames", () => ExportOriginalsAsync(true), exports);
        var projects = Group("Review snapshots");
        Item("Export review snapshot", ExportSnapshotAsync, projects);
        Item("Import reviews (preserve existing)", ImportSnapshotAsync, projects);
        Item("Pause analysis", () => { Vm.Suspend(); return Task.CompletedTask; });
        Item("Privacy", () => { Vm.Status = "Photos and AI stay on this device. No analytics or ads. Imports are private copies. Reviews autosave locally. No automatic project sync or mobile Google login is enabled."; return Task.CompletedTask; });
        menu.Open(this);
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
                SuggestedFileName = "AlbumSelection",
                DefaultExtension = format,
                FileTypeChoices = [new FilePickerFileType(format.ToUpperInvariant()) { Patterns = ["*." + format], MimeTypes = [mime] }]
            });
            if (file is null) return;
            using (file)
            {
                await using var input = File.OpenRead(temp); await using var output = await file.OpenWriteAsync();
                await input.CopyToAsync(output); Vm.Status = "Export saved.";
            }
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    private async Task ExportSnapshotAsync()
    {
        var file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new() { SuggestedFileName = "AlbumReviews", DefaultExtension = "json" });
        if (file is null) return;
        using (file) { await using var output = await file.OpenWriteAsync(); await ReviewSnapshotService.WriteAsync(output, Vm.Photos); }
        Vm.Status = "Metadata snapshot exported without paths, credentials, originals or face data.";
    }
    private Task ExportOriginalsAsync() => ExportOriginalsAsync(false);
    private Task<ExportGroupingControl?> ChooseExportSettingsAsync(string format)
    {
        var settings = new ExportGroupingControl(format);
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
        var snapshot = photos.Select(p => CopySource.From(p).ToPhoto()).ToArray();
        Task<CopyExportPlan> Plan(CopyConflictOptions options, IReadOnlyDictionary<string, CopyConflictOverride>? overrides = null) =>
            Task.Run(() => CopyExportPlanner.PlanAsync("Photos", snapshot, settings.Options, options, overrides, archive: true));
        var plan = await Plan(copyOptions ?? CopyExportPreferences.Load().Defaults);
        if (forcePreview || plan.RequiresReview)
        {
            var reviewed = await CopyConflictDialogs.ReviewAsync(this, plan, (options, overrides) => Plan(options, overrides));
            if (reviewed is null) { Vm.Status = "Original export cancelled before copying."; return; }
            plan = reviewed;
        }
        var file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new() { SuggestedFileName = "AlbumOriginals", DefaultExtension = "zip" });
        if (file is null) return;
        using (file)
        {
            await using var output = await file.OpenWriteAsync();
            var report = await OriginalZipExporter.ExportPlannedAsync(output, plan, new LocalPhotoSource(), (entry, _) => CopyConflictDialogs.AskAsync(this, entry));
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
