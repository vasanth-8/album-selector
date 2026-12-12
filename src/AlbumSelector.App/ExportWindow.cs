using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using System.Text.Json;

namespace AlbumSelector.App;

public sealed class ExportWindow : Window
{
    public ExportWindow(MainViewModel vm)
    {
        Title = "Export your selection"; Width = 680; Height = 650; MinWidth = 540; MinHeight = 500; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var photos = vm.All.Where(p => p.IsSelected).OrderBy(p => p.SelectionOrder).ToArray();
        var mode = new ComboBox { ItemsSource = Enum.GetValues<CategoryMode>(), SelectedItem = CategoryMode.Hierarchy, HorizontalAlignment = HorizontalAlignment.Stretch };
        var originalMode = new ComboBox { ItemsSource = Enum.GetValues<CategoryMode>(), SelectedItem = CategoryMode.Hierarchy, HorizontalAlignment = HorizontalAlignment.Stretch };
        var depth = new NumericUpDown { Value = 2, Minimum = 1, Maximum = 32 };
        var format = new ComboBox { ItemsSource = new[] { "CSV", "TXT", "XLSX", "JSON", "PDF" }, SelectedIndex = 0 };
        var preview = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        CategoryOptions Options(ComboBox box) => new((CategoryMode)(box.SelectedItem ?? CategoryMode.Hierarchy), (int)(depth.Value ?? 2));
        void Update()
        {
            var options = Options(originalMode);
            preview.Text = string.Join('\n', photos.GroupBy(p => CategoryMapper.Map(p, options)).Take(14).Select(g => $"{(g.Key.Length == 0 ? "(destination root)" : g.Key)}   ·   {g.Count()} photos   ·   {g.Sum(p => p.Size) / 1048576d:0.0} MB"));
        }
        originalMode.SelectionChanged += (_, _) => Update(); depth.ValueChanged += (_, _) => Update(); Update();
        var list = new Button { Content = "Export filename list", Classes = { "accent" } };
        var originals = new Button { Content = "Copy original photographs" };
        var contact = new Button { Content = "Export PDF contact sheet" };
        var progress = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        var cancel = new Button { Content = "Cancel running export", IsVisible = false };
        CancellationTokenSource? cancellation = null;
        cancel.Click += (_, _) => cancellation?.Cancel();
        async Task Run(Func<CancellationToken, Task> action)
        {
            cancellation = new(); list.IsEnabled = originals.IsEnabled = contact.IsEnabled = false; cancel.IsVisible = true;
            try { await action(cancellation.Token); }
            catch (OperationCanceledException) { progress.Text = "Export cancelled. Completed copies remain. Originals are unchanged."; }
            catch (Exception e) { progress.Text = e.Message; }
            finally { cancellation.Dispose(); cancellation = null; list.IsEnabled = originals.IsEnabled = contact.IsEnabled = true; cancel.IsVisible = false; }
        }
        list.Click += async (_, _) =>
        {
            string ext = (format.SelectedItem?.ToString() ?? "CSV").ToLowerInvariant();
            var output = await StorageProvider.SaveFilePickerAsync(new() { Title = "Export filename list", SuggestedFileName = "Album-selection." + ext, DefaultExtension = ext, FileTypeChoices = [new(ext.ToUpperInvariant()) { Patterns = ["*." + ext] }] });
            if (output?.TryGetLocalPath() is not { } path) return;
            var options = Options(mode);
            await Run(async ct => { await new ExportService().FilenameListAsync(path, photos, options, ct); progress.Text = $"Exported {photos.Length} filenames to {path}"; });
        };
        originals.Click += async (_, _) =>
        {
            var output = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Choose original-photo export destination" });
            if (output.FirstOrDefault()?.TryGetLocalPath() is not { } folder) return;
            var options = Options(originalMode);
            await Run(async ct =>
            {
                var report = await new ExportService().CopyOriginalsAsync(folder, photos, options, new Progress<ExportProgress>(p => progress.Text = $"{p.Completed}/{p.Total} · {p.File}"), ct, vm.Drive);
                string reportPath = ExportService.UniquePath(Path.Combine(folder, "AlbumSelector-export-report.json"));
                await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), ct);
                progress.Text = $"Copied {report.Count(p => p.Error is null)}/{photos.Length}. Report: {reportPath}";
            });
        };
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
          new TextBlock { Text = "Filename-list categories" }, mode, new TextBlock { Text = "Original-photo categories (independent)" }, originalMode,
          new TextBlock { Text = "Folder depth for Depth mode" }, depth, new TextBlock { Text = "Destination preview · existing originals are kept with unique suffixes", FontSize = 11 }, preview,
          new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { format, list } }, originals, contact, progress, cancel }
            }
        };
    }
}
