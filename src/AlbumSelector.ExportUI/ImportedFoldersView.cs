using AlbumSelector.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.Input.Platform;

namespace AlbumSelector.ExportUI;

public sealed class ImportedFoldersView : StackPanel
{
    public ImportedFoldersView(IReadOnlyList<PhotoSource> sources, string? selectedId = null)
    {
        Margin = new Thickness(20); Spacing = 12;
        Children.Add(new TextBlock { Text = "Imported folders and sources", FontSize = 22, TextWrapping = TextWrapping.Wrap });
        Children.Add(new TextBlock { Text = $"{sources.Count:N0} sources in this project. Choose one to see its full location.", TextWrapping = TextWrapping.Wrap });
        var picker = new ComboBox
        {
            Name = "ImportedSourcePicker",
            ItemsSource = sources,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            ItemTemplate = new FuncDataTemplate<PhotoSource>((source, _) => new TextBlock { Text = source?.Name, TextWrapping = TextWrapping.Wrap }),
            PlaceholderText = "No imported folders or sources"
        };
        var kind = new TextBlock { Name = "ImportedSourceKind", TextWrapping = TextWrapping.Wrap };
        var location = new TextBox { Name = "ImportedSourceLocation", IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 70, MaxHeight = 180 };
        var copy = new Button { Name = "CopyImportedSourceLocation", Content = "Copy location", MinHeight = 40 };
        var status = new TextBlock { Name = "ImportedSourceStatus", TextWrapping = TextWrapping.Wrap };
        picker.SelectionChanged += (_, _) =>
        {
            var source = picker.SelectedItem as PhotoSource;
            kind.Text = source is null ? "" : source.Id == "mobile-imports" ? "App-managed imported photographs (stored copy location)" : source.Kind.StartsWith("drive", StringComparison.Ordinal) ? "Google Drive link" : "Imported folder location";
            location.Text = source?.Location ?? "";
            copy.IsEnabled = !string.IsNullOrWhiteSpace(source?.Location);
            status.Text = source is null ? "Add a folder or open a Drive link to see it here." : string.IsNullOrWhiteSpace(source.Location)
                ? "The device did not provide an original folder location for these individually imported photographs." : "You can select and copy the full location above.";
        };
        copy.Click += async (_, _) =>
        {
            try
            {
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                if (clipboard is null) { status.Text = "Clipboard unavailable. Select the location text to copy it."; return; }
                await clipboard.SetTextAsync(location.Text ?? ""); status.Text = "Location copied.";
            }
            catch (Exception) { status.Text = "Could not copy. Select the location text to copy it manually."; }
        };
        Children.Add(picker); Children.Add(kind); Children.Add(location); Children.Add(copy); Children.Add(status);
        picker.SelectedItem = sources.FirstOrDefault(s => s.Id == selectedId) ?? sources.FirstOrDefault();
        if (sources.Count == 0) { copy.IsEnabled = false; status.Text = "Add a folder or open a Drive link to see it here."; }
    }

    public static Task<bool> ShowAsync(Control owner, IReadOnlyList<PhotoSource> sources, string? selectedId = null)
    {
        var view = new ImportedFoldersView(sources, selectedId);
        var close = new Button { Name = "CloseImportedFolders", Content = "Close", MinHeight = 40 }; view.Children.Add(close);
        return CopyConflictDialogs.ShowAsync<bool>(owner, view, done => close.Click += (_, _) => done(true), "Imported folders", width: 700, height: 470);
    }
}
