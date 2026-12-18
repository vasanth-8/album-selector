using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;

namespace AlbumSelector.ExportUI;

public sealed class RecentProjectsView : StackPanel
{
    public event Action<RecentProjectEntry?>? Completed;
    public RecentProjectsView(IReadOnlyList<RecentProjectEntry> entries, double maximumWidth = 640)
    {
        Margin = new Thickness(16); Spacing = 12; MaxWidth = Math.Max(1, maximumWidth);
        Children.Add(new TextBlock { Text = "Recent projects", FontSize = 22 });
        Children.Add(new TextBlock { Text = "Review changes save automatically on this device. Choose a project to reopen it. Use Save project / backup to transfer it to another device.", TextWrapping = TextWrapping.Wrap });
        var list = new ListBox
        {
            Name = "RecentProjectList",
            ItemsSource = entries,
            MinHeight = 120,
            MaxHeight = 280,
            ItemTemplate = new FuncDataTemplate<RecentProjectEntry>((entry, _) => new TextBlock { Text = entry?.Label + (entry?.IsCurrent == true ? " · Current" : ""), TextWrapping = TextWrapping.Wrap })
        };
        var open = new Button { Name = "OpenRecentProject", Content = "Open project", MinHeight = 40, IsEnabled = false };
        var close = new Button { Content = "Close", MinHeight = 40 };
        list.SelectionChanged += (_, _) => open.IsEnabled = list.SelectedItem is RecentProjectEntry;
        open.Click += (_, _) => Completed?.Invoke(list.SelectedItem as RecentProjectEntry); close.Click += (_, _) => Completed?.Invoke(null);
        Children.Add(list); Children.Add(open); Children.Add(close);
        list.SelectedItem = entries.FirstOrDefault();
        if (entries.Count == 0) Children.Insert(2, new TextBlock { Text = "Your autosaved project will appear here after you begin reviewing photographs.", TextWrapping = TextWrapping.Wrap });
    }
    public static Task<RecentProjectEntry?> ShowAsync(Control owner, IReadOnlyList<RecentProjectEntry> entries)
    {
        var top = TopLevel.GetTopLevel(owner)!; var view = new RecentProjectsView(entries, Math.Min(640, Math.Max(1, top.Bounds.Width - 80)));
        return CopyConflictDialogs.ShowAsync<RecentProjectEntry?>(owner, view, done => view.Completed += done, "Recent projects", height: 520);
    }
}
