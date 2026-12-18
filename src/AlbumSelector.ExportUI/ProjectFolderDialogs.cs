using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace AlbumSelector.ExportUI;

public static class ProjectFolderDialogs
{
    public static Task<bool> ConfirmRemovalAsync(Control owner, string folder, int photos, int selected)
    {
        var remove = new Button { Name = "ConfirmFolderRemoval", Content = "Remove from project", MinHeight = 40 };
        var cancel = new Button { Content = "Cancel", MinHeight = 40 };
        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            Children = {
            new TextBlock { Text = "Remove folder from project?", FontSize = 22, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = folder, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = $"{photos:N0} photographs · {selected:N0} selected. Includes subfolders.", TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "Original photographs stay where they are. A project backup is saved before removing the folder and its review entries. Removed subfolders stay excluded when you refresh this source.", TextWrapping = TextWrapping.Wrap },
            new UniformGrid { Rows = 1, Columns = 2, Children = { remove, cancel } }
        }
        };
        return CopyConflictDialogs.ShowAsync<bool>(owner, panel, done => { remove.Click += (_, _) => done(true); cancel.Click += (_, _) => done(false); }, "Remove folder from project");
    }
}
