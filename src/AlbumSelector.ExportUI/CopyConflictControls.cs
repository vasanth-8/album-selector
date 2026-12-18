using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlbumSelector.ExportUI;

// Shared native desktop/mobile controls; the export engine has no UI dependency.
public sealed class CopyConflictSettings : UserControl
{
    private readonly CopyExportPreferences preferences = CopyExportPreferences.Load();
    private readonly ComboBox policy = new() { ItemsSource = Enum.GetValues<FilenameConflictPolicy>() };
    private readonly ComboBox strategy = new() { ItemsSource = Enum.GetValues<ConflictRenameStrategy>() };
    private readonly TextBox template = new() { PlaceholderText = "{name}_{source}_{n}" };
    private readonly CheckBox onlyConflicts = new() { Content = "Rename only conflicting photographs" };
    private readonly CheckBox manifest = new() { Content = "Write export manifest" };
    private readonly CheckBox remember = new() { Content = "Remember as my default configuration" };
    public CopyConflictOptions Options => new()
    {
        Policy = (FilenameConflictPolicy)(policy.SelectedItem ?? FilenameConflictPolicy.AskOnce),
        RenameStrategy = (ConflictRenameStrategy)(strategy.SelectedItem ?? ConflictRenameStrategy.NumericSuffix),
        Template = template.Text ?? "{name}_{n}",
        RenameOnlyConflicts = onlyConflicts.IsChecked != false,
        WriteManifest = manifest.IsChecked != false
    };
    public CopyConflictSettings()
    {
        Set(preferences.Defaults);
        var presets = new ComboBox { ItemsSource = preferences.Presets.Select(p => p.Name).ToArray(), PlaceholderText = "Saved export presets" };
        var name = new TextBox { PlaceholderText = "Preset name" };
        var save = new Button { Content = "Save preset", MinHeight = 48 };
        var message = new TextBlock { TextWrapping = TextWrapping.Wrap };
        presets.SelectionChanged += (_, _) => { if (presets.SelectedIndex >= 0) Set(preferences.Presets[presets.SelectedIndex].Conflicts); };
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) { message.Text = "Enter a preset name."; return; }
            string title = name.Text.Trim();
            preferences.Presets.RemoveAll(p => p.Name.Equals(title, StringComparison.OrdinalIgnoreCase));
            preferences.Presets.Add(new(title, Options, Categories)); preferences.Save();
            presets.ItemsSource = preferences.Presets.Select(p => p.Name).ToArray(); message.Text = "Preset saved.";
        };
        Content = new StackPanel
        {
            Spacing = 8,
            Children = { new TextBlock { Text = "Filename conflicts" }, policy,
            new TextBlock { Text = "Rename strategy" }, strategy, template,
            new TextBlock { Text = "Template tokens: {name}, {source}, {parent}, {category}, {n}. Extension is preserved.", TextWrapping = TextWrapping.Wrap, FontSize = 11 },
            onlyConflicts, manifest, remember, presets, name, save, message }
        };
    }
    public CategoryOptions Categories { get; set; } = new();
    public void Remember(CopyConflictOptions? confirmed = null)
    { if (remember.IsChecked == true) { preferences.Defaults = confirmed ?? Options; preferences.Save(); } }
    private void Set(CopyConflictOptions options)
    { policy.SelectedItem = options.Policy; strategy.SelectedItem = options.RenameStrategy; template.Text = options.Template; onlyConflicts.IsChecked = options.RenameOnlyConflicts; manifest.IsChecked = options.WriteManifest; }
}

public sealed class CopyConflictReview : UserControl
{
    private CopyExportPlan current;
    private readonly Dictionary<string, CopyConflictOverride> overrides = [];
    private readonly ComboBox resolution = new() { ItemsSource = new[] { FilenameConflictPolicy.KeepBoth, FilenameConflictPolicy.Skip, FilenameConflictPolicy.Overwrite, FilenameConflictPolicy.CompareHashes }, SelectedItem = FilenameConflictPolicy.KeepBoth };
    private readonly CheckBox applyAll = new() { Content = "Apply to all conflicts", IsChecked = true };
    private readonly CheckBox overwrite = new() { Content = "I explicitly authorize replacing the previewed destination files" };
    private readonly TextBox filename = new() { PlaceholderText = "Optional destination filename for the selected photograph" };
    private readonly ListBox rows;
    private readonly TextBlock summary = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button confirm = new() { Content = "Confirm plan and export", MinHeight = 48 };
    public CopyExportPlan CurrentPlan => current;
    public event Action<CopyExportPlan?>? Completed;
    public CopyConflictReview(CopyExportPlan plan, Func<CopyConflictOptions, IReadOnlyDictionary<string, CopyConflictOverride>, Task<CopyExportPlan>> replan)
    {
        current = plan;
        if (plan.Options.Policy is FilenameConflictPolicy.KeepBoth or FilenameConflictPolicy.Skip or FilenameConflictPolicy.Overwrite or FilenameConflictPolicy.CompareHashes)
            resolution.SelectedItem = plan.Options.Policy;
        rows = new ListBox
        {
            MinHeight = 150,
            MaxHeight = 320,
            ItemsSource = plan.Entries,
            ItemTemplate = new FuncDataTemplate<CopyPlanEntry>((entry, _) => new TextBlock
            {
                Text = entry is null ? "" : $"{entry.Source.SourceName} / {entry.Source.RelativePath} → {entry.ProposedPath}\n{entry.Action} · {entry.Explanation}",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(4)
            })
        };
        var apply = new Button { Content = "Apply resolution / refresh preview", MinHeight = 48 };
        var cancel = new Button { Content = "Cancel export", MinHeight = 48 };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var strategy = new ComboBox { ItemsSource = Enum.GetValues<ConflictRenameStrategy>(), SelectedItem = plan.Options.RenameStrategy };
        var template = new TextBox { Text = plan.Options.Template };
        bool dirty = false;
        object? acceptedPolicy = resolution.SelectedItem, acceptedStrategy = strategy.SelectedItem;
        string acceptedTemplate = template.Text ?? "", acceptedFilename = filename.Text ?? "";
        bool? acceptedAll = applyAll.IsChecked;
        void AcceptDisplay()
        {
            acceptedPolicy = resolution.SelectedItem; acceptedStrategy = strategy.SelectedItem;
            acceptedTemplate = template.Text ?? ""; acceptedFilename = filename.Text ?? ""; acceptedAll = applyAll.IsChecked;
            dirty = false; confirm.IsEnabled = true;
        }
        void Dirty()
        {
            dirty = !Equals(resolution.SelectedItem, acceptedPolicy) || !Equals(strategy.SelectedItem, acceptedStrategy) ||
                (template.Text ?? "") != acceptedTemplate || (filename.Text ?? "") != acceptedFilename || applyAll.IsChecked != acceptedAll;
            confirm.IsEnabled = !dirty;
        }
        resolution.SelectionChanged += (_, _) => Dirty(); strategy.SelectionChanged += (_, _) => Dirty();
        template.TextChanged += (_, _) => Dirty(); filename.TextChanged += (_, _) => Dirty(); applyAll.IsCheckedChanged += (_, _) => Dirty();
        void Update()
        {
            summary.Text = $"{current.SelectedCount:N0} selected · {current.NonConflictingCount:N0} non-conflicting · {current.ConflictingCount:N0} conflicting\nDestination: {current.Destination}\nAll proposed paths are listed below. Nothing has been copied.";
            rows.ItemsSource = current.Entries; overwrite.IsVisible = current.Entries.Any(e => e.Action == CopyDisposition.Overwrite);
            overwrite.IsChecked = false;
        }
        apply.Click += async (_, _) =>
        {
            apply.IsEnabled = confirm.IsEnabled = false;
            try
            {
                var policy = (FilenameConflictPolicy)resolution.SelectedItem!;
                var options = current.Options with { RenameStrategy = (ConflictRenameStrategy)strategy.SelectedItem!, Template = template.Text ?? "{name}_{n}" };
                if (applyAll.IsChecked == true) { options = options with { Policy = policy }; overrides.Clear(); }
                else
                {
                    if (rows.SelectedItem is not CopyPlanEntry selected) throw new InvalidOperationException("Select a photograph for an individual override.");
                    overrides[selected.Source.Id] = new(policy, string.IsNullOrWhiteSpace(filename.Text) ? null : filename.Text);
                }
                current = await replan(options, overrides); Update(); AcceptDisplay(); error.Text = "Preview updated. Review every proposed filename before confirming.";
            }
            catch (Exception e) { error.Text = e.Message; }
            finally { apply.IsEnabled = true; }
        };
        confirm.Click += (_, _) =>
        {
            try { if (!dirty) Completed?.Invoke(current.Confirm(overwrite.IsChecked == true)); }
            catch (InvalidOperationException e) { error.Text = e.Message; }
        };
        cancel.Click += (_, _) => Completed?.Invoke(null);
        Update();
        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 8,
            Children = {
            new TextBlock { Text = "Resolve export conflicts", FontSize = 22 }, summary, rows, resolution, applyAll,
            new TextBlock { Text = "Rename strategy" }, strategy, template, filename, apply, overwrite, error, confirm, cancel }
        };
    }
}

public static class CopyConflictDialogs
{
    public static Task<CopyConflictOptions?> ConfigureAsync(Control anchor)
    {
        var settings = new CopyConflictSettings();
        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(12) };
        panel.Children.Add(settings);
        var use = new Button { Content = "Use these export settings", MinHeight = 48 };
        panel.Children.Add(use);
        return ShowAsync<CopyConflictOptions?>(anchor, panel, done => use.Click += (_, _) => { settings.Remember(); done(settings.Options); });
    }
    public static Task<CopyExportPlan?> ReviewAsync(Control anchor, CopyExportPlan plan,
        Func<CopyConflictOptions, IReadOnlyDictionary<string, CopyConflictOverride>, Task<CopyExportPlan>> replan)
    {
        var view = new CopyConflictReview(plan, replan);
        return ShowAsync<CopyExportPlan?>(anchor, view, done => view.Completed += done);
    }
    public static Task<CopyConflictOverride?> AskAsync(Control anchor, CopyPlanEntry entry)
    {
        var panel = new StackPanel { Margin = new Thickness(16), Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = entry.Source.Name + " → " + entry.ProposedPath + "\n" + entry.Explanation, TextWrapping = TextWrapping.Wrap });
        var authorize = new CheckBox { Content = "Explicitly authorize replacing this destination file" }; panel.Children.Add(authorize);
        var buttons = new List<(Button Button, FilenameConflictPolicy Policy)>();
        foreach (var policy in new[] { FilenameConflictPolicy.KeepBoth, FilenameConflictPolicy.Skip, FilenameConflictPolicy.CompareHashes, FilenameConflictPolicy.Overwrite })
        { var button = new Button { Content = policy.ToString(), MinHeight = 48 }; panel.Children.Add(button); buttons.Add((button, policy)); }
        var cancel = new Button { Content = "Cancel export", MinHeight = 48 }; panel.Children.Add(cancel);
        return ShowAsync<CopyConflictOverride?>(anchor, panel, done =>
        {
            foreach (var item in buttons) item.Button.Click += (_, _) => { if (item.Policy != FilenameConflictPolicy.Overwrite || authorize.IsChecked == true) done(new(item.Policy)); };
            cancel.Click += (_, _) => done(null);
        });
    }
    public static Task<T> ShowAsync<T>(Control anchor, Control view, Action<Action<T>> bind, string title = "Export conflict resolution", double width = 760, double height = 760)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var top = TopLevel.GetTopLevel(anchor)!;
        if (top is Window owner)
        {
            var dialog = new ScreenAwareWindow
            {
                Title = title,
                Width = width,
                Height = height,
                MinWidth = 420,
                MinHeight = 400,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new ScrollViewer { Content = view }
            };
            bind(result => { completion.TrySetResult(result); dialog.Close(); });
            dialog.Closed += (_, _) => completion.TrySetResult(default!);
            _ = dialog.ShowDialog(owner);
        }
        else
        {
            var flyout = new Flyout { Content = new ScrollViewer { Content = view, AllowAutoHide = false, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, MaxHeight = Math.Max(1, top.Bounds.Height - 40), MaxWidth = Math.Max(1, top.Bounds.Width - 24) } };
            bind(result => { completion.TrySetResult(result); flyout.Hide(); });
            flyout.Closed += (_, _) => completion.TrySetResult(default!); flyout.ShowAt(anchor);
        }
        return completion.Task;
    }
}
