using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AlbumSelector.ExportUI;

public sealed class SourceRelinkReviewView : StackPanel
{
    public event Action<bool>? Completed;
    public SourceRelinkReviewView(SourceRelinkPlan plan, double maximumWidth = 640)
    {
        MaxWidth = Math.Max(1, maximumWidth); Margin = new Thickness(16); Spacing = 12;
        var apply = new Button { Name = "ConfirmSourceRelink", Content = "Relink matched photographs", MinHeight = 40, IsEnabled = plan.Matches.Count > 0 };
        var cancel = new Button { Content = "Cancel", MinHeight = 40 };
        Children.Add(new TextBlock { Text = "Relink " + plan.Source.Name, FontSize = 20, TextWrapping = TextWrapping.Wrap });
        Children.Add(new TextBlock { Text = plan.Summary, TextWrapping = TextWrapping.Wrap });
        Children.Add(new TextBlock { Name = "RelinkExplanation", Text = "Matched originals are copied into private storage. Known hashes and sizes are checked. Photo IDs, Keep and reviews are preserved. Missing or ambiguous files stay unchanged. A project backup is saved. Source photographs remain untouched.", TextWrapping = TextWrapping.Wrap });
        Children.Add(new TextBox { Name = "RelinkMissingPaths", IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 160, IsVisible = plan.Missing.Count + plan.Ambiguous.Count > 0, Text = string.Join('\n', plan.Missing.Select(p => "Missing: " + p).Concat(plan.Ambiguous.Select(p => "Ambiguous: " + p)).Take(100)) });
        Children.Add(apply); Children.Add(cancel);
        apply.Click += (_, _) => Completed?.Invoke(true); cancel.Click += (_, _) => Completed?.Invoke(false);
    }
    public static Task<bool> ShowAsync(Control owner, SourceRelinkPlan plan)
    {
        var top = TopLevel.GetTopLevel(owner)!;
        var view = new SourceRelinkReviewView(plan, Math.Min(640, Math.Max(1, top.Bounds.Width - 80)));
        return CopyConflictDialogs.ShowAsync<bool>(owner, view, done => view.Completed += done, "Relink source folder", height: 560);
    }
}
