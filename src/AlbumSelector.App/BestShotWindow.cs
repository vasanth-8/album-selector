using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace AlbumSelector.App;

public sealed record AnalysisReviewItem(string Label, BestShotGroup? Group, IReadOnlyList<PhotoAssessment> Photos)
{
    public override string ToString() => Label;
}

public sealed class BestShotWindow : AlbumSelector.ExportUI.ScreenAwareWindow
{
    private readonly MainViewModel vm;
    private readonly BestShotAnalysis analysis;
    private readonly ListBox items = new() { Name = "AnalysisItems" };
    private readonly ComboBox left = new() { Name = "LeftCandidate", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox right = new() { Name = "RightCandidate", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly Image[] previews = [new() { Stretch = Stretch.Uniform }, new() { Stretch = Stretch.Uniform }];
    private readonly ScrollViewer[] viewers = [new(), new()];
    private readonly Bitmap?[] bitmaps = new Bitmap?[2];
    private readonly CancellationTokenSource?[] requests = new CancellationTokenSource?[2];
    private readonly TextBlock[] captions = [new() { TextWrapping = TextWrapping.Wrap }, new() { TextWrapping = TextWrapping.Wrap }];
    private AnalysisReviewItem? active;
    private double zoom = 1;
    private bool disposed;
    public BestShotWindow(MainViewModel model, BestShotAnalysis result)
    {
        vm = model; analysis = result;
        Title = "Best Shot Finder · All photograph types"; Width = 1250; Height = 860; MinWidth = 960; MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var names = new NameScope(); NameScope.SetNameScope(this, names);
        this.Bind(BackgroundProperty, this.GetResourceObservable("ShellBackground"));
        names.Register("AnalysisItems", items); names.Register("LeftCandidate", left); names.Register("RightCandidate", right);
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new Thickness(20), RowSpacing = 12 };
        root.Children.Add(new TextBlock { Text = $"{result.Groups.Count} similar groups · {result.Standalone.Count} unique / standalone assessments · {result.Failures.Count} unavailable", FontSize = 19 });
        var workspace = new Grid { ColumnDefinitions = new ColumnDefinitions("260,*,*"), RowDefinitions = new RowDefinitions("*,180"), ColumnSpacing = 14, RowSpacing = 12 };
        Grid.SetRow(workspace, 1); root.Children.Add(workspace); Grid.SetRowSpan(items, 2); workspace.Children.Add(items);
        var template = new FuncDataTemplate<Photo>((p, _) => new TextBlock { Text = $"{p?.Name} · {p?.Quality:0.#}/100", TextTrimming = TextTrimming.CharacterEllipsis });
        left.ItemTemplate = template; right.ItemTemplate = template;
        for (int n = 0; n < 2; n++)
        {
            int side = n; var panel = new DockPanel { LastChildFill = true };
            var selector = n == 0 ? left : right; DockPanel.SetDock(selector, Dock.Top); panel.Children.Add(selector);
            var toolbar = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8) };
            toolbar.Children.Add(captions[n]);
            var keep = new Button { Name = n == 0 ? "KeepLeft" : "KeepRight", Content = "Keep this photograph" };
            names.Register(keep.Name!, keep);
            keep.Click += (_, _) => { if (selector.SelectedItem is Photo p) { vm.Bulk([p], photo => photo.IsSelected = true); Explain(p); } };
            var prefer = new Button { Content = "Use as manual recommendation", Name = n == 0 ? "RecommendLeft" : "RecommendRight", Classes = { "accent" } };
            names.Register(prefer.Name!, prefer);
            prefer.Click += (_, _) => { if (selector.SelectedItem is Photo p) ChooseManual(p); };
            toolbar.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { keep, prefer } });
            DockPanel.SetDock(toolbar, Dock.Bottom); panel.Children.Add(toolbar);
            viewers[n].Content = previews[n]; viewers[n].HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
            viewers[n].VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
            panel.Children.Add(viewers[n]); Grid.SetColumn(panel, n + 1); workspace.Children.Add(panel);
            selector.SelectionChanged += (_, _) => { LoadPreview(side, selector.SelectedItem as Photo); if (selector.SelectedItem is Photo p) Explain(p); };
        }
        var detailScroll = new ScrollViewer { Content = details }; Grid.SetColumn(detailScroll, 1); Grid.SetRow(detailScroll, 1); Grid.SetColumnSpan(detailScroll, 2); workspace.Children.Add(detailScroll);
        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        void Button(string label, Action action) { var button = new Button { Content = label }; button.Click += (_, _) => action(); footer.Children.Add(button); }
        Button("Fit previews", () => { zoom = 1; ResizePreviews(); });
        Button("Zoom +", () => { zoom = Math.Min(4, zoom * 1.4); ResizePreviews(); });
        Button("Zoom −", () => { zoom = Math.Max(1, zoom / 1.4); ResizePreviews(); });
        Button("Done", Close);
        footer.Children.Add(new TextBlock { Text = "Display-sized previews · unique photographs are preserved · no automatic rejection", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Opacity = .65 });
        Grid.SetRow(footer, 2); root.Children.Add(footer); Content = root;
        var entries = result.Groups.Select((g, i) => new AnalysisReviewItem($"Group {i + 1} · {g.Photos.Count} photos", g, g.Photos.Select(p => result.Assessments.First(a => a.Photo.Id == p.Id)).ToArray()))
            .Concat(result.Standalone.Select(a => new AnalysisReviewItem($"Unique · {a.Photo.Name} · {a.Quality.Score:0.#}/100", null, [a]))).ToArray();
        items.ItemsSource = entries;
        items.SelectionChanged += (_, _) =>
        {
            if (items.SelectedItem is not AnalysisReviewItem item) return; active = item;
            left.ItemsSource = item.Photos.Select(a => a.Photo).ToArray();
            right.ItemsSource = item.Group is null ? result.Assessments.Select(a => a.Photo).ToArray() : item.Photos.Select(a => a.Photo).ToArray();
            left.SelectedItem = item.Photos.Select(a => a.Photo).FirstOrDefault(p => p.BestShotOverride) ?? item.Group?.Recommendation ?? item.Photos[0].Photo;
            right.SelectedItem = (right.ItemsSource as Photo[])?.FirstOrDefault(p => p != left.SelectedItem);
        };
        items.SelectedIndex = entries.Length > 0 ? 0 : -1;
        if (entries.Length == 0) details.Text = "No photographs could be assessed.\n" + string.Join('\n', result.Failures.Take(20));
        SizeChanged += (_, _) => ResizePreviews();
        Closed += (_, _) =>
        {
            disposed = true;
            for (int i = 0; i < 2; i++) { requests[i]?.Cancel(); requests[i]?.Dispose(); previews[i].Source = null; bitmaps[i]?.Dispose(); }
        };
    }
    public void ChooseManual(Photo photo)
    {
        var group = analysis.Groups.FirstOrDefault(g => g.Photos.Any(p => p.Id == photo.Id));
        var candidates = group?.Photos ?? new[] { photo };
        vm.Bulk(candidates, p => p.BestShotOverride = p.Id == photo.Id);
        details.Text = $"Manual recommendation saved: {photo.Name}. Other selections and unique photographs were preserved.\n" + photo.AnalysisReason;
    }
    private void Explain(Photo photo)
    {
        var assessment = analysis.Assessments.First(a => a.Photo.Id == photo.Id);
        details.Text = $"{assessment.Content.Kind} · {assessment.Content.Humans}\n{assessment.Content.Explanation}\n{assessment.Quality.Explanation}\n" +
            string.Join('\n', assessment.Quality.Metrics.Select(m => $"{m.Metric}: {(m.Value is { } v ? v.ToString("P0") : "unavailable")} · {m.Explanation}")) +
            $"\nConfigured local providers: {assessment.Provider}";
    }
    private async void LoadPreview(int side, Photo? photo)
    {
        requests[side]?.Cancel(); requests[side]?.Dispose(); requests[side] = new(); var ct = requests[side]!.Token;
        previews[side].Source = null; bitmaps[side]?.Dispose(); bitmaps[side] = null;
        if (photo is null) { captions[side].Text = "Choose another photograph to compare."; return; }
        captions[side].Text = $"{photo.Name} · {photo.Quality:0.#}/100";
        try
        {
            var bytes = photo.DriveId is null ? await vm.Images.PreviewAsync(photo, vm.PreviewEdge, ct) : await vm.Drive.PreviewAsync(photo, vm.Images, ct, vm.PreviewEdge);
            ct.ThrowIfCancellationRequested(); if (disposed) return;
            bitmaps[side] = new Bitmap(new MemoryStream(bytes)); previews[side].Source = bitmaps[side]; ResizePreviews();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (!ct.IsCancellationRequested && !disposed) captions[side].Text = "Preview unavailable: " + e.Message; }
    }
    private void ResizePreviews()
    {
        for (int n = 0; n < 2; n++) { previews[n].Width = Math.Max(100, viewers[n].Bounds.Width - 18) * zoom; previews[n].Height = Math.Max(100, viewers[n].Bounds.Height - 18) * zoom; }
    }
}
