using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public class PortableProjectTests
{
    [AvaloniaFact]
    public async Task ReopenTransferredProjectRelocateRootAndExportOnlyKeptOriginals()
    {
        using var files = new TestFolder(); files.Image("DeviceA/Photos/Family/keep.jpg"); files.Image("DeviceA/Photos/Other/leave.jpg", SkiaSharp.SKColors.Red);
        string oldRoot = files.File("DeviceA/Photos"), newRoot = Path.GetFullPath(files.File("DeviceB/Originals")), project = files.File("DeviceB/Transferred.albumproject");
        Directory.CreateDirectory(files.File("DeviceB"));
        byte[] expected = await File.ReadAllBytesAsync(files.File("DeviceA/Photos/Family/keep.jpg"), TestContext.Current.CancellationToken);
        string id;
        var first = new MainViewModel(new UserPreferences());
        try
        {
            await first.OpenProjectAsync(files.File("DeviceA/project.albumproject")); await first.AddFolderAsync(oldRoot);
            var kept = first.All.Single(p => p.Name == "keep.jpg"); id = kept.Id;
            kept.IsSelected = true; kept.Category = "Wedding"; kept.Tags = "family, candid"; kept.Rating = 4; kept.IsFavourite = true;
            await first.SaveAsAsync(project);
        }
        finally { await first.DisposeAsync(); }
        Directory.Move(oldRoot, newRoot); // Only generated test fixtures, within this test directory.
        var reopened = new MainViewModel(new UserPreferences());
        try
        {
            await reopened.OpenProjectAsync(project);
            var kept = Assert.Single(reopened.All.Where(p => p.IsSelected)); Assert.Equal(id, kept.Id); Assert.False(File.Exists(kept.Path));
            reopened.CurrentFolder = reopened.Folders.First(f => f.RelativePath.Length == 0);
            await reopened.RelocateCurrentSourceAsync(newRoot);
            kept = Assert.Single(reopened.All.Where(p => p.IsSelected));
            Assert.Equal(id, kept.Id); Assert.Equal("Wedding", kept.Category); Assert.Equal("Family, Candid", kept.Tags); Assert.Equal(4, kept.Rating); Assert.True(kept.IsFavourite);
            Assert.Equal(Path.Combine(newRoot, "Family", "keep.jpg"), kept.Path);
            Assert.Equal(newRoot, Assert.Single(reopened.Sources).Location);
            string output = files.File("DeviceB/Output");
            var plan = await CopyExportPlanner.PlanAsync(output, [kept], new(CategoryMode.Hierarchy), new() { Policy = FilenameConflictPolicy.KeepBoth }, ct: TestContext.Current.CancellationToken);
            var report = await PlannedCopyExporter.ExecuteAsync(plan, ct: TestContext.Current.CancellationToken);
            Assert.Equal(1, report.Copied); Assert.Equal(0, report.Failed);
            string copied = Assert.Single(Directory.GetFiles(output, "*.jpg", SearchOption.AllDirectories));
            Assert.Equal(expected, await File.ReadAllBytesAsync(copied, TestContext.Current.CancellationToken));
            Assert.Equal(expected, await File.ReadAllBytesAsync(kept.Path, TestContext.Current.CancellationToken));
            Assert.True(File.Exists(report.ManifestPath)); Assert.EndsWith(Path.Combine("Family", "keep.jpg"), copied);
            Assert.False(reopened.All.Single(p => p.Name == "leave.jpg").IsSelected);
        }
        finally { await reopened.DisposeAsync(); }
        await using var saved = new ProjectStore(project); await saved.InitialiseAsync();
        Assert.Equal(newRoot, Assert.Single(await saved.ReadSourcesAsync()).Location);
        Assert.Equal(id, Assert.Single((await saved.ReadPhotosAsync()).Where(p => p.IsSelected)).Id);
    }

    [AvaloniaFact]
    public async Task AnalysisActionsAreOutsideSidebarAndMarkersRemainOnGallery()
    {
        var window = new MainWindow(); window.Show(); window.UpdateLayout();
        try
        {
            var sidebar = window.FindControl<Border>("Sidebar")!;
            Assert.DoesNotContain(sidebar.GetVisualDescendants().OfType<Button>(), b => b.Content?.ToString()?.Contains("Duplicate Finder") == true || b.Content?.ToString()?.Contains("Best Shot Finder") == true);
            var action = window.FindControl<Button>("AnalysisMenuButton")!;
            Assert.DoesNotContain(action, sidebar.GetVisualDescendants());
            action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var items = action.ContextMenu!.Items.OfType<MenuItem>().ToArray();
            Assert.DoesNotContain(items, item => ReferenceEquals(item.Command, window.ViewModel.FindDuplicatesCommand));
            Assert.DoesNotContain("Duplicates", window.ViewModel.Filters);
            Assert.Contains(items, item => Equals(item.Header, "Mark best choices on thumbnails"));
            action.ContextMenu.Close();
        }
        finally
        {
            var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close(); await closed.Task;
        }
    }
}
