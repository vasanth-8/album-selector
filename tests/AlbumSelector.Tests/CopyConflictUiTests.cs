using AlbumSelector.Core;
using AlbumSelector.ExportUI;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class CopyConflictUiTests
{
    [AvaloniaFact]
    public async Task ConsolidatedDialogAppliesOneDecisionAndExportsItsExactPreview()
    {
        using var folder = new TestFolder(); var a = folder.Image("Wedding/a.jpg"); var b = folder.Image("Reception/a.jpg"); var c = folder.Image("Reception/b.jpg");
        var photos = new[] { a, b, c }; string target = folder.File("Export");
        Task<CopyExportPlan> Plan(CopyConflictOptions options, IReadOnlyDictionary<string, CopyConflictOverride>? overrides = null) =>
            CopyExportPlanner.PlanAsync(target, photos, new(CategoryMode.Flat), options, overrides);
        var initial = await Plan(new()); var review = new CopyConflictReview(initial, (options, overrides) => Plan(options, overrides));
        var window = new Window { Width = 900, Height = 1000, Content = new ScrollViewer { Content = review } }; window.Show(); window.UpdateLayout();
        var all = review.GetLogicalDescendants().OfType<CheckBox>().Single(c => Equals(c.Content, "Apply to all conflicts"));
        Assert.True(all.IsChecked);
        Assert.Equal(3, review.CurrentPlan.SelectedCount); Assert.Equal(2, review.CurrentPlan.ConflictingCount);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.True(review.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Confirm plan and export")).IsEnabled);
        var policy = review.GetLogicalDescendants().OfType<ComboBox>().First(); policy.SelectedItem = FilenameConflictPolicy.Skip;
        var apply = review.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Apply resolution / refresh preview"));
        var confirm = review.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Confirm plan and export"));
        Assert.False(confirm.IsEnabled);
        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (int n = 0; !confirm.IsEnabled && n < 100; n++) await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.True(confirm.IsEnabled); Assert.Equal(CopyDisposition.Skip, review.CurrentPlan.Entries[1].Action);
        CopyExportPlan? accepted = null; review.Completed += plan => accepted = plan;
        confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.NotNull(accepted);
        var report = await PlannedCopyExporter.ExecuteAsync(accepted!); Assert.Equal(2, report.Copied); Assert.Equal(1, report.Skipped);
        Assert.Equal(accepted!.Entries.Select(e => e.ProposedPath), report.Entries.Select(e => e.ActualDestination));
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        window.UpdateLayout(); using var render = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(900, 1000), new Vector(96, 96)); render.Render(window);
        render.Save(Path.Combine(root!.FullName, "artifacts", "CONFLICT_REVIEW.png")); window.Close();
    }

    [AvaloniaFact]
    public async Task PhoneSizedDialogAllowsIndividualOverrideAndRequiresOverwriteConsent()
    {
        using var folder = new TestFolder(); var a = folder.Image("sources/A/a.jpg"); var b = folder.Image("sources/B/a.jpg");
        a.RelativePath = "A/a.jpg"; b.RelativePath = "B/a.jpg";
        string target = folder.File("Export"); Directory.CreateDirectory(target); File.WriteAllBytes(Path.Combine(target, "a.jpg"), [9]);
        Task<CopyExportPlan> Plan(CopyConflictOptions options, IReadOnlyDictionary<string, CopyConflictOverride>? overrides = null) =>
            CopyExportPlanner.PlanAsync(target, new[] { a, b }, new(CategoryMode.Flat), options, overrides);
        var review = new CopyConflictReview(await Plan(new()), (options, overrides) => Plan(options, overrides));
        var window = new Window { Width = 390, Height = 844, Content = new ScrollViewer { Content = review } }; window.Show(); window.UpdateLayout();
        var all = review.GetLogicalDescendants().OfType<CheckBox>().Single(c => Equals(c.Content, "Apply to all conflicts")); all.IsChecked = false;
        review.GetLogicalDescendants().OfType<ListBox>().Single().SelectedIndex = 1;
        review.GetLogicalDescendants().OfType<ComboBox>().First().SelectedItem = FilenameConflictPolicy.Overwrite;
        var apply = review.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Apply resolution / refresh preview"));
        var confirm = review.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Confirm plan and export"));
        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (int n = 0; !confirm.IsEnabled && n < 100; n++) await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.Equal(CopyDisposition.Rename, review.CurrentPlan.Entries[0].Action); Assert.Equal(CopyDisposition.Overwrite, review.CurrentPlan.Entries[1].Action);
        CopyExportPlan? accepted = null; review.Completed += plan => accepted = plan;
        confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.Null(accepted);
        review.GetLogicalDescendants().OfType<CheckBox>().Single(c => c.Content?.ToString()?.StartsWith("I explicitly") == true).IsChecked = true;
        confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.NotNull(accepted);
        var report = await PlannedCopyExporter.ExecuteAsync(accepted!); Assert.Equal(2, report.Copied); Assert.Equal(1, report.Overwritten); window.Close();
    }
}
