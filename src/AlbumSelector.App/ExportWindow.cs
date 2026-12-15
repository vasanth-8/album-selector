using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using System.Text.Json;
using AlbumSelector.ExportUI;

namespace AlbumSelector.App;

public sealed class ExportWindow : Window
{
    public ExportWindow(MainViewModel vm)
    {
        Title = "Export your selection"; Width = 680; Height = 650; MinWidth = 540; MinHeight = 500; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var photos = vm.All.Where(p => p.IsSelected).OrderBy(p => p.SelectionOrder).ToArray();
        var mode = new ExportCategoryPicker { Name = "FilenameCategoryPicker" };
        var originalMode = new ExportCategoryPicker { Name = "OriginalCategoryPicker" };
        var groupList = new CheckBox { Name = "GroupFilenameList", Content = "Group filename list by category", IsChecked = false };
        var categoryFolders = new CheckBox { Name = "OrganiseExportFolders", Content = "Organise copied photographs into category folders", IsChecked = false };
        var detailed = new CheckBox { Name = "IncludeExportMetadata", Content = "Include detailed metadata (source, path, size, rating and tags)", IsChecked = false };
        mode.IsEnabled = originalMode.IsEnabled = false;
        var format = new ComboBox { ItemsSource = new[] { "CSV", "TXT", "XLSX", "JSON", "PDF" }, SelectedIndex = 0 };
        var formatHelp = new TextBlock { Text = ExportTypeHelp.Describe("csv"), TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        format.SelectionChanged += (_, _) => formatHelp.Text = ExportTypeHelp.Describe(format.SelectedItem?.ToString() ?? "csv");
        var conflicts = new CopyConflictSettings();
        var previewCopy = new Button { Content = "Review all destination filenames before copying" };
        var preview = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        CategoryOptions Options(ExportCategoryPicker box) => (ReferenceEquals(box, originalMode) ? categoryFolders.IsChecked : groupList.IsChecked) == true ? box.Options : new(CategoryMode.Flat);
        void Update()
        {
            var options = Options(originalMode);
            preview.Text = string.Join('\n', photos.GroupBy(p => CategoryMapper.Map(p, options)).Take(14).Select(g => $"{(g.Key.Length == 0 ? "(destination root)" : g.Key)}   ·   {g.Count()} photos   ·   {g.Sum(p => p.Size) / 1048576d:0.0} MB"));
        }
        originalMode.OptionsChanged += Update; Update();
        categoryFolders.IsCheckedChanged += (_, _) => { originalMode.IsEnabled = categoryFolders.IsChecked == true; Update(); };
        groupList.IsCheckedChanged += (_, _) => mode.IsEnabled = groupList.IsChecked == true;
        var list = new Button { Content = "Export filename list", Classes = { "accent" } };
        var originals = new Button { Content = "Copy original photographs" };
        var contact = new Button { Content = "Export PDF contact sheet" };
        var progress = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        var cancel = new Button { Content = "Cancel running export", IsVisible = false };
        CancellationTokenSource? cancellation = null;
        cancel.Click += (_, _) => cancellation?.Cancel();
        async Task Run(Func<CancellationToken, Task> action)
        {
            cancellation = new(); list.IsEnabled = originals.IsEnabled = contact.IsEnabled = previewCopy.IsEnabled = false; cancel.IsVisible = true;
            try { await action(cancellation.Token); }
            catch (OperationCanceledException) { progress.Text = "Export cancelled. Completed copies remain. Originals are unchanged."; }
            catch (Exception e) { progress.Text = e.Message; }
            finally { cancellation.Dispose(); cancellation = null; list.IsEnabled = originals.IsEnabled = contact.IsEnabled = previewCopy.IsEnabled = true; cancel.IsVisible = false; }
        }
        list.Click += async (_, _) =>
        {
            string ext = (format.SelectedItem?.ToString() ?? "CSV").ToLowerInvariant();
            var output = await StorageProvider.SaveFilePickerAsync(new() { Title = "Export filename list", SuggestedFileName = "Album-selection." + ext, DefaultExtension = ext, FileTypeChoices = [new(ext.ToUpperInvariant()) { Patterns = ["*." + ext] }] });
            if (output?.TryGetLocalPath() is not { } path) return;
            var options = Options(mode);
            bool includeMetadata = detailed.IsChecked == true;
            await Run(async ct => { await new ExportService().FilenameListAsync(path, photos, options, ct, includeMetadata); progress.Text = $"Exported {photos.Length} filenames to {path}"; });
        };
        async Task CopySelectedAsync(bool forcePreview)
        {
            var output = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Choose original-photo export destination" });
            if (output.FirstOrDefault()?.TryGetLocalPath() is not { } folder) return;
            var options = Options(originalMode);
            conflicts.Categories = options;
            await Run(async ct =>
            {
                var snapshot = photos.Select(p => CopySource.From(p).ToPhoto()).ToArray();
                Task<CopyExportPlan> Plan(CopyConflictOptions settings, IReadOnlyDictionary<string, CopyConflictOverride>? overrides = null) =>
                    Task.Run(() => CopyExportPlanner.PlanAsync(folder, snapshot, options, settings, overrides, vm.Drive, ct: ct), ct);
                progress.Text = "Scanning destination conflicts before copying…";
                var plan = await Plan(conflicts.Options);
                if (forcePreview || plan.RequiresReview || plan.Entries.Any(e => e.Action == CopyDisposition.Overwrite))
                {
                    var reviewed = await CopyConflictDialogs.ReviewAsync(this, plan, (settings, overrides) => Plan(settings, overrides));
                    if (reviewed is null) { progress.Text = "Export cancelled before copying."; return; }
                    plan = reviewed;
                }
                conflicts.Remember(plan.Options);
                var report = await PlannedCopyExporter.ExecuteAsync(plan, vm.Drive,
                    new Progress<ExportProgress>(p => progress.Text = $"{p.Completed}/{p.Total} · {p.File}"),
                    (entry, _) => CopyConflictDialogs.AskAsync(this, entry), ct);
                progress.Text = report.Summary + (report.ManifestPath is null ? "" : " Manifest: " + report.ManifestPath);
            });
        }
        originals.Click += async (_, _) => await CopySelectedAsync(false);
        previewCopy.Click += async (_, _) => await CopySelectedAsync(true);
        contact.Click += async (_, _) =>
        {
            var output = await StorageProvider.SaveFilePickerAsync(new() { Title = "PDF contact sheet", SuggestedFileName = "Album-contact-sheet.pdf", FileTypeChoices = [new("PDF") { Patterns = ["*.pdf"] }] });
            if (output?.TryGetLocalPath() is not { } path) return;
            var options = Options(mode);
            await Run(async ct =>
            {
                ExportService.RejectSourceDestination(path, photos); if (File.Exists(path)) throw new IOException("Choose a new filename.");
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".partial";
                try { await Task.Run(() => ExportService.WritePdf(temp, photos, options, true, ct), ct); File.Move(temp, path); }
                finally { if (File.Exists(temp)) File.Delete(temp); }
                progress.Text = "Contact sheet exported. Drive originals require a local copy for PDF image embedding.";
            });
        };
        Closing += (_, e) => { if (cancellation is not null) { e.Cancel = true; cancellation.Cancel(); } };
        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(28),
                Spacing = 12,
                Children =
        { new TextBlock { Text = "Ready for the next chapter.", FontSize = 25 }, new TextBlock { Text = $"{photos.Length:N0} selected photographs · {photos.Sum(p => p.Size) / 1048576d:N1} MB", Opacity = .65 },
          groupList, mode, detailed, categoryFolders, originalMode,
          new TextBlock { Text = "Destination preview (grouping off means no category folders)", FontSize = 11 }, preview,
          new Expander { Header = "Copy conflict settings and presets", Content = conflicts }, previewCopy,
          new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { format, list } }, formatHelp,
          new TextBlock { Text = ExportTypeHelp.Describe("originals"), TextWrapping = TextWrapping.Wrap, FontSize = 12 }, originals,
          new TextBlock { Text = ExportTypeHelp.Describe("contact"), TextWrapping = TextWrapping.Wrap, FontSize = 12 }, contact, progress, cancel }
            }
        };
    }
}
