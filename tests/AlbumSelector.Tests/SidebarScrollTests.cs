using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class SidebarScrollTests
{
    [AvaloniaFact]
    public async Task ClickingNestedFoldersFiltersByFullPathAndSourceAfterScrolling()
    {
        using var directory = new TestFolder(); var fixture = directory.Image();
        string project = directory.File("nested.albumproject");
        await using (var store = new ProjectStore(project))
        {
            await store.InitialiseAsync();
            foreach (string source in new[] { "one", "two" })
            {
                await store.AddSourceAsync(new(source, source, directory.Path));
                foreach (string path in new[] { "ENGAGEMENT & RECEPTION /RECEPTION CANDID /a.jpg", "ENGAGEMENT & RECEPTION /TRADITIONAL PHOTOS 1/b.jpg", "WEDDING /CANDID PHOTOS /c.jpg", "WEDDING /TRADITIONAL PHOTOS 1/d.jpg", "WEDDING EXTRA/e.jpg" })
                {
                    var photo = new Photo { Id = source + path, SourceId = source, Path = fixture.Path, RelativePath = path, Size = fixture.Size, ModifiedUtc = fixture.ModifiedUtc };
                    await store.UpsertPhotosAsync([photo]);
                }
            }
        }
        var window = new MainWindow { Width = 1040, Height = 640 }; await window.ViewModel.OpenProjectAsync(project);
        try
        {
            window.Show(); window.UpdateLayout();
            var list = window.FindControl<ListBox>("SourceFolders")!;
            foreach (var folder in window.ViewModel.Folders.Where(f => f.RelativePath.Length > 0).ToArray())
            {
                list.ScrollIntoView(folder); window.UpdateLayout();
                await Task.Delay(30, TestContext.Current.CancellationToken); window.UpdateLayout();
                var item = list.GetVisualDescendants().OfType<ListBoxItem>().Single(i => ReferenceEquals(i.DataContext, folder));
                item.BringIntoView(); window.UpdateLayout();
                var point = item.TranslatePoint(new Point(60, item.Bounds.Height / 2), window)!.Value;
                window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
                await Task.Delay(40, TestContext.Current.CancellationToken);
                Assert.Equal(folder, window.ViewModel.CurrentFolder);
                Assert.Contains(folder.RelativePath, window.ViewModel.ViewScope);
                Assert.NotEmpty(window.ViewModel.Visible);
                Assert.All(window.ViewModel.Visible, p => { Assert.Equal(folder.SourceId, p.SourceId); Assert.True(p.Folder == folder.RelativePath || p.Folder.StartsWith(folder.RelativePath + "/", StringComparison.Ordinal)); });
            }
        }
        finally { await Close(window); }
    }
    [AvaloniaFact]
    public async Task RescanningASourcePreservesTheSelectedFolderAndItsGalleryFilter()
    {
        using var directory = new TestFolder(); directory.Image("Wedding/Candid/a.jpg"); directory.Image("Wedding/Traditional/b.jpg"); directory.Image("Other/c.jpg");
        var window = new MainWindow(); await window.ViewModel.OpenProjectAsync(directory.File("refresh.albumproject")); await window.ViewModel.AddFolderAsync(directory.Path);
        try
        {
            window.Show(); window.UpdateLayout();
            var folder = window.ViewModel.Folders.Single(f => f.RelativePath == "Wedding/Candid");
            window.FindControl<ListBox>("SourceFolders")!.SelectedItem = folder;
            Assert.Single(window.ViewModel.Visible);
            await window.ViewModel.RefreshSourcesAsync();
            Assert.Equal(folder, window.ViewModel.CurrentFolder);
            Assert.Equal("a.jpg", Assert.Single(window.ViewModel.Visible).Name);
            Assert.Contains("Wedding/Candid", window.ViewModel.ViewScope);
            Assert.Same(window.ViewModel.CurrentFolder, window.FindControl<ListBox>("SourceFolders")!.SelectedItem);
        }
        finally { await Close(window); }
    }
    [AvaloniaFact]
    public async Task FolderListSharesOneScrollSurfaceAndRemainsVirtualized()
    {
        var window = new MainWindow { Width = 1040, Height = 640, RequestedThemeVariant = ThemeVariant.Dark };
        for (int i = 0; i < 1000; i++) window.ViewModel.Folders.Add(new("s", $"Folder{i:D4}", $"Folder {i:D4}"));
        window.Show(); window.UpdateLayout(); await Task.Delay(40, TestContext.Current.CancellationToken); window.UpdateLayout();
        var sidebar = window.FindControl<Border>("Sidebar")!; var scroll = window.FindControl<ScrollViewer>("SidebarScroll")!;
        var folders = window.FindControl<ListBox>("SourceFolders")!;
        Assert.Empty(folders.GetVisualDescendants().OfType<ScrollViewer>());
        Assert.Single(sidebar.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>()
            .Where(bar => bar.Orientation == Avalonia.Layout.Orientation.Vertical && bar.IsVisible));
        Assert.True(scroll.Extent.Height > 10000);
        Assert.InRange(folders.GetVisualDescendants().OfType<ListBoxItem>().Count(), 0, 100);
        scroll.Offset = new(0, 10000); window.UpdateLayout(); await Task.Delay(30, TestContext.Current.CancellationToken); window.UpdateLayout();
        Assert.InRange(folders.GetVisualDescendants().OfType<ListBoxItem>().Count(), 1, 100);
        var point = folders.GetVisualDescendants().OfType<ListBoxItem>()
            .Select(item => item.TranslatePoint(new Point(30, 10), window)!.Value)
            .First(point => point.Y > scroll.TranslatePoint(default, window)!.Value.Y && point.Y < scroll.TranslatePoint(new Point(0, scroll.Bounds.Height), window)!.Value.Y);
        double before = scroll.Offset.Y; window.MouseWheel(point, new Vector(0, -3)); window.UpdateLayout();
        Assert.True(scroll.Offset.Y > before);
        scroll.Offset = new(0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)); window.UpdateLayout();
        var assign = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Assign to selected"));
        var bottom = assign.TranslatePoint(new Point(0, assign.Bounds.Height), scroll)!.Value.Y;
        Assert.InRange(bottom, 0, scroll.Bounds.Height + 1);
        var settings = window.FindControl<Button>("SettingsButton")!; var help = window.FindControl<Button>("HelpButton")!;
        var footer = window.FindControl<Border>("StatusFooter")!;
        Assert.True(help.TranslatePoint(new Point(0, help.Bounds.Height), window)!.Value.Y <= footer.TranslatePoint(default, window)!.Value.Y);
        Assert.True(settings.IsVisible); Assert.True(help.IsVisible);
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        using var image = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1040, 640), new Vector(96, 96)); image.Render(window);
        image.Save(Path.Combine(root!.FullName, "artifacts", "SIDEBAR-SINGLE-SCROLL.png"));
        await Close(window);
    }

    [AvaloniaFact]
    public async Task FolderSelectionStillFiltersPhotosAndCanReachTheLastFolder()
    {
        using var directory = new TestFolder(); directory.Image("A/a.jpg"); directory.Image("B/b.jpg");
        var window = new MainWindow(); await window.ViewModel.OpenProjectAsync(directory.File("folders.albumproject")); await window.ViewModel.AddFolderAsync(directory.Path);
        window.Show(); window.UpdateLayout();
        var list = window.FindControl<ListBox>("SourceFolders")!;
        var folder = window.ViewModel.Folders.Single(f => f.RelativePath == "B"); list.SelectedItem = folder;
        Assert.Same(folder, window.ViewModel.CurrentFolder); Assert.Equal("b.jpg", Assert.Single(window.ViewModel.Visible).Name);
        window.ViewModel.ClearFolder(); Assert.Equal(2, window.ViewModel.Visible.Count);
        await Close(window);
    }
    private static async Task Close(MainWindow window)
    {
        var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
}
