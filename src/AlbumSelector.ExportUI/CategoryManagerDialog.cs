using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AlbumSelector.ExportUI;

public static class CategoryManagerDialog
{
    public static Task<bool> ShowAsync(Control owner, Func<IReadOnlyList<string>> categories, Func<string, int> count, Func<string, string?, Task> apply)
    {
        var picker = new ComboBox { Name = "ManagedCategory", ItemsSource = categories(), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, PlaceholderText = "Choose category" };
        var name = new TextBox { Name = "CategoryNewName", PlaceholderText = "New category name" };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var rename = new Button { Name = "RenameCategoryEverywhere", Content = "Rename everywhere" };
        var remove = new Button { Name = "RemoveCategoryEverywhere", Content = "Remove category from all photos" };
        var close = new Button { Content = "Close" };
        picker.SelectionChanged += (_, _) => { name.Text = picker.SelectedItem as string ?? ""; status.Text = picker.SelectedItem is string selected ? $"Used by {count(selected):N0} photographs in this project." : "Choose a category."; };
        async Task Apply(bool delete)
        {
            if (picker.SelectedItem is not string selected) { status.Text = "Choose a category first."; return; }
            string next = name.Text?.Trim() ?? ""; if (!delete && next.Length == 0) { status.Text = "Type a new name."; return; }
            int affected = count(selected); rename.IsEnabled = remove.IsEnabled = false;
            try { await apply(selected, delete ? null : next); picker.ItemsSource = categories(); picker.SelectedItem = delete ? null : next; status.Text = $"{(delete ? "Removed" : "Renamed")} category on {affected:N0} photographs. Undo is available."; }
            catch (Exception e) { status.Text = e.Message; }
            finally { rename.IsEnabled = remove.IsEnabled = true; }
        }
        rename.Click += async (_, _) => await Apply(false); remove.Click += async (_, _) => await Apply(true);
        var panel = new StackPanel { Margin = new Thickness(20), Spacing = 12, Children = { new TextBlock { Text = "Manage project categories", FontSize = 22 }, new TextBlock { Text = "Rename updates every photograph using this category, including hidden folders. Renaming to an existing name merges categories. Remove clears the category label; photographs and original folders stay untouched.", TextWrapping = TextWrapping.Wrap }, picker, name, status, rename, remove, close } };
        return CopyConflictDialogs.ShowAsync<bool>(owner, panel, done => close.Click += (_, _) => done(true), "Manage categories", width: 700, height: 520);
    }
}
