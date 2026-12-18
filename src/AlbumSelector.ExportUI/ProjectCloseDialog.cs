using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AlbumSelector.ExportUI;

public enum ProjectCloseChoice { Cancel, SaveCopy, CloseAutosaved }
public static class ProjectCloseDialog
{
    public static Task<ProjectCloseChoice> ShowAsync(Control owner, string title)
    {
        var save = new Button { Name = "SaveProjectCopyBeforeClose", Content = "Save project copy…", Classes = { "accent" }, MinHeight = 40 };
        var close = new Button { Name = "CloseAutosavedProject", Content = "Close — autosaved locally", MinHeight = 40 };
        var cancel = new Button { Name = "CancelProjectClose", Content = "Cancel", MinHeight = 40 };
        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            Children = {
            new TextBlock { Text = "Save a project copy before closing?", FontSize = 22, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "Selections and reviews are autosaved on this device and available from Recent projects. Save a transferable .albumproject copy to use on another device. Original photographs are separate and must be available there too.", TextWrapping = TextWrapping.Wrap }, save, close, cancel }
        };
        return CopyConflictDialogs.ShowAsync<ProjectCloseChoice>(owner, panel, done => { save.Click += (_, _) => done(ProjectCloseChoice.SaveCopy); close.Click += (_, _) => done(ProjectCloseChoice.CloseAutosaved); cancel.Click += (_, _) => done(ProjectCloseChoice.Cancel); }, "Save project copy", width: 620, height: 450);
    }
}
