using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.ExportUI;
using AlbumSelector.Mobile;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public class RecentProjectsAndCloseTests
{
    [Fact]
    public void RecentHistoryIncludesAutosaveOrdersOpenedFilesAndExcludesAutomaticBackups()
    {
        using var folder = new TestFolder(); Directory.CreateDirectory(folder.File("Projects"));
        string auto = folder.File("Mobile.albumproject"), one = folder.File("Projects/One.albumproject"), two = folder.File("Projects/Two.albumproject"), backup = folder.File("Projects/One.before-relink.albumproject");
        foreach (string path in new[] { auto, one, two, backup }) File.WriteAllText(path, "fixture");
        var history = new RecentProjectHistory(folder.Path); history.Remember(one); history.Remember(two); history.Remember(one);
        var entries = new RecentProjectHistory(folder.Path).Find(one);
        Assert.Equal(Path.GetFullPath(one), entries[0].Path); Assert.Equal(Path.GetFullPath(two), Path.GetFullPath(entries[1].Path));
        Assert.Single(entries, e => e.Label == "Autosaved workspace"); Assert.DoesNotContain(entries, e => e.Label.Contains("before-relink", StringComparison.Ordinal)); Assert.Equal(3, entries.Count);
        Assert.Equal(entries.Count, entries.Select(e => e.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [AvaloniaFact]
    public async Task MobileRecentButtonReopensAutosavedReviewWithoutManualSave()
    {
        using var folder = new TestFolder(); var photo = folder.Image();
        await using var vm = new MobileWorkspace(folder.File("mobile"));
        await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://test/photo", photo.Name), _ => Task.FromResult<Stream>(File.OpenRead(photo.Path)), TestContext.Current.CancellationToken);
        await vm.BulkReviewAsync(vm.Photos, p => { p.IsSelected = true; p.Category = "Family"; });
        await vm.NewProjectAsync(); Assert.Empty(vm.Photos);
        var view = new MobileView { DataContext = vm }; var owner = new Window { Width = 360, Height = 760, Content = view }; owner.Show(); owner.UpdateLayout();
        try
        {
            view.FindControl<Button>("RecentProjectsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (int i = 0; i < 100 && owner.OwnedWindows.Count == 0; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            var dialog = Assert.Single(owner.OwnedWindows); dialog.UpdateLayout();
            var panel = dialog.GetVisualDescendants().OfType<RecentProjectsView>().Single();
            var list = panel.Children.OfType<ListBox>().Single(); var autosave = list.Items.OfType<RecentProjectEntry>().Single(e => e.Label == "Autosaved workspace");
            list.SelectedItem = autosave; panel.Children.OfType<Button>().Single(b => b.Name == "OpenRecentProject").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (int i = 0; i < 100 && vm.Photos.Count == 0; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
            var restored = Assert.Single(vm.Photos); Assert.True(restored.IsSelected); Assert.Equal("Family", restored.Category);
        }
        finally { foreach (var dialog in owner.OwnedWindows.ToArray()) dialog.Close(); owner.Close(); }
    }

    [AvaloniaFact]
    public async Task DesktopRecentButtonAndCloseChoicesAreAvailableWithoutDiscardingReviews()
    {
        using var folder = new TestFolder(); folder.Image(); var owner = new MainWindow();
        await owner.ViewModel.OpenProjectAsync(folder.File("project.albumproject")); await owner.ViewModel.AddFolderAsync(folder.Path);
        owner.ViewModel.All[0].IsSelected = true; owner.Show(); owner.UpdateLayout();
        try
        {
            Assert.NotNull(owner.FindControl<Button>("RecentProjectsButton")); Assert.True(new UserPreferences().PromptForProjectCopyOnExit);
            var cancel = owner.ConfirmProjectCopyBeforeCloseAsync();
            var dialog = Assert.Single(owner.OwnedWindows); dialog.UpdateLayout();
            dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CancelProjectClose").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(await cancel); Assert.True(owner.IsVisible); Assert.True(owner.ViewModel.All[0].IsSelected);
            var close = owner.ConfirmProjectCopyBeforeCloseAsync(); dialog = Assert.Single(owner.OwnedWindows); dialog.UpdateLayout();
            dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CloseAutosavedProject").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(await close); Assert.True(owner.ViewModel.All[0].IsSelected);
        }
        finally { var done = new TaskCompletionSource(); owner.Closed += (_, _) => done.TrySetResult(); owner.Close(); await done.Task; }
    }

    [AvaloniaFact]
    public async Task TransferableCopyIncludesLatestAutosavedReviewsAndRequiresOverwriteConsent()
    {
        using var folder = new TestFolder(); var image = folder.Image(); string project = folder.File("project.albumproject"), copy = folder.File("copy.albumproject");
        var vm = new MainViewModel(new UserPreferences());
        try
        {
            await vm.OpenProjectAsync(project); await vm.AddFolderAsync(folder.Path);
            var photo = Assert.Single(vm.All); photo.IsSelected = true; photo.Category = "Wedding";
            File.WriteAllText(copy, "preserve me");
            await Assert.ThrowsAsync<IOException>(() => vm.SaveProjectCopyAsync(copy)); Assert.Equal("preserve me", File.ReadAllText(copy));
            await vm.SaveProjectCopyAsync(copy, overwrite: true);
            await Assert.ThrowsAsync<IOException>(() => vm.SaveProjectCopyAsync(project, overwrite: true));
            await Assert.ThrowsAsync<IOException>(() => vm.SaveProjectCopyAsync(image.Path, overwrite: true));
            await using var stored = new ProjectStore(copy); await stored.InitialiseAsync();
            var restored = Assert.Single(await stored.ReadPhotosAsync()); Assert.Equal(photo.Id, restored.Id); Assert.True(restored.IsSelected); Assert.Equal("Wedding", restored.Category);
        }
        finally { await vm.DisposeAsync(); }
    }
}
