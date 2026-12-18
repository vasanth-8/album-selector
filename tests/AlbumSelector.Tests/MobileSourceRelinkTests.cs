using AlbumSelector.Core;
using AlbumSelector.Mobile;
using AlbumSelector.ExportUI;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using System.Reflection;
using AlbumSelector.Services;
using Avalonia.Headless.XUnit;
using System.IO.Compression;
using System.Security.Cryptography;
using Xunit;

namespace AlbumSelector.Tests;

public class MobileSourceRelinkTests
{
    private static async Task<(string Project, PhotoSource Source, List<RelinkFile> Files, byte[] Kept)> Fixture(TestFolder folder)
    {
        var first = folder.Image("Originals/Family/keep.jpg"); var second = folder.Image("Originals/Other/leave.jpg", SkiaSharp.SKColors.Red);
        var source = new PhotoSource("source", "Wedding", "C:\\old-device\\Wedding", "local");
        var inputs = new List<RelinkFile>(); byte[] kept = [];
        foreach (var p in new[] { first, second })
        {
            byte[] bytes = await File.ReadAllBytesAsync(p.Path, TestContext.Current.CancellationToken);
            string relative = Path.GetRelativePath(folder.File("Originals"), p.Path).Replace('\\', '/');
            inputs.Add(new(relative, new(PhotoReferenceKind.ContentUri, "content://new-device/" + relative, p.Name, bytes.Length), _ => Task.FromResult<Stream>(new MemoryStream(bytes))));
            p.SourceId = source.Id; p.RelativePath = relative; p.Path = "C:\\old-device\\Wedding\\" + relative.Replace('/', '\\');
            p.ContentHash = Convert.ToHexString(SHA256.HashData(bytes));
            if (p == first) { kept = bytes; p.IsSelected = true; p.Category = "Wedding"; p.Tags = "Family, Candid"; p.Rating = 4; p.IsFavourite = true; p.SelectionOrder = 7; }
        }
        string project = folder.File("mobile/Projects/Transferred.albumproject");
        await using var store = new ProjectStore(project); await store.InitialiseAsync(); await store.AddSourceAsync(source);
        await store.UpsertPhotosAsync([first, second]); await store.SaveReviewAsync([first, second]);
        return (project, source, inputs, kept);
    }

    [AvaloniaFact]
    public async Task MobileRelinksProviderStreamsPreservesReviewsReopensAndExportsOnlyKeptOriginal()
    {
        using var folder = new TestFolder(); var fixture = await Fixture(folder); var workspace = folder.File("mobile");
        string keptId;
        await using (var vm = new MobileWorkspace(workspace))
        {
            await vm.OpenProjectAsync(fixture.Project); var kept = Assert.Single(vm.Photos, p => p.IsSelected); keptId = kept.Id;
            Assert.False(File.Exists(kept.Path));
            var plan = await vm.PlanSourceRelinkAsync(fixture.Source.Id, fixture.Files);
            Assert.Equal(2, plan.Matches.Count); Assert.Empty(plan.Missing); Assert.Empty(plan.Ambiguous);
            var report = await vm.RelinkSourceAsync(plan, "content://new-device/tree/Wedding", TestContext.Current.CancellationToken);
            Assert.Equal(2, report.Relinked); Assert.True(File.Exists(report.BackupPath)); Assert.False(vm.Busy);
            Assert.Same(kept, Assert.Single(vm.Photos, p => p.IsSelected)); Assert.Equal(keptId, kept.Id);
            Assert.Equal("Wedding", kept.Category); Assert.Equal("Family, Candid", kept.Tags); Assert.Equal(4, kept.Rating); Assert.True(kept.IsFavourite); Assert.Equal(7, kept.SelectionOrder);
            Assert.Equal(fixture.Kept, await File.ReadAllBytesAsync(kept.Path, TestContext.Current.CancellationToken));
            await using var output = new MemoryStream();
            await OriginalZipExporter.ExportAsync(output, [kept], new OriginalPhotoSource(vm.Drive), new(CategoryMode.Hierarchy), TestContext.Current.CancellationToken, new() { Policy = FilenameConflictPolicy.KeepBoth });
            output.Position = 0; using var zip = new ZipArchive(output, ZipArchiveMode.Read, true);
            var image = Assert.Single(zip.Entries, e => e.FullName.EndsWith(".jpg")); Assert.Equal("Photos/Family/keep.jpg", image.FullName);
            using var bytes = new MemoryStream(); await image.Open().CopyToAsync(bytes, TestContext.Current.CancellationToken); Assert.Equal(fixture.Kept, bytes.ToArray());
        }
        await using var reopened = new MobileWorkspace(workspace); await reopened.InitializeAsync();
        var restored = Assert.Single(reopened.Photos, p => p.IsSelected); Assert.Equal(keptId, restored.Id); Assert.True(File.Exists(restored.Path)); Assert.Equal(4, restored.Rating);
        Assert.Equal("content://new-device/tree/Wedding", (await reopened.ReadImportedSourcesAsync()).Single(s => s.Id == fixture.Source.Id).Location);
        Assert.Equal(2, reopened.Photos.Count);
    }

    [AvaloniaFact]
    public async Task CancellationAndChangedContentLeaveSavedPathsAndReviewsUnchanged()
    {
        using var folder = new TestFolder(); var fixture = await Fixture(folder);
        await using var vm = new MobileWorkspace(folder.File("mobile")); await vm.OpenProjectAsync(fixture.Project);
        var paths = vm.Photos.ToDictionary(p => p.Id, p => p.Path);
        var plan = await vm.PlanSourceRelinkAsync(fixture.Source.Id, fixture.Files);
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => vm.RelinkSourceAsync(plan, "content://cancelled", cancelled.Token));
        var bad = fixture.Files.Select(f => f with { Open = _ => Task.FromResult<Stream>(new MemoryStream(new byte[f.Reference.Length!.Value])) }).ToArray();
        await Assert.ThrowsAsync<IOException>(() => vm.RelinkSourceAsync(SourceRelinkPlanner.Create(plan.Source, vm.Photos, bad) with { ProjectPath = Path.GetFullPath(fixture.Project) }, "content://wrong", TestContext.Current.CancellationToken));
        Assert.False(vm.Busy); Assert.All(vm.Photos, p => Assert.Equal(paths[p.Id], p.Path)); Assert.Single(vm.Photos, p => p.IsSelected);
        await using var store = new ProjectStore(fixture.Project); await store.InitialiseAsync();
        Assert.All(await store.ReadPhotosAsync(), p => Assert.Equal(paths[p.Id], p.Path));
        Assert.Equal(fixture.Source.Location, (await store.ReadSourcesAsync()).Single(s => s.Id == fixture.Source.Id).Location);
        Assert.Empty(Directory.GetDirectories(folder.File("mobile/Originals")));
    }

    [AvaloniaFact]
    public async Task PartialPlanDoesNotGuessBetweenAmbiguousNamesOrCreateNewPhotos()
    {
        using var folder = new TestFolder(); var fixture = await Fixture(folder);
        await using var vm = new MobileWorkspace(folder.File("mobile")); await vm.OpenProjectAsync(fixture.Project);
        var duplicate = fixture.Files[0] with { RelativePath = fixture.Files[0].RelativePath.ToUpperInvariant() };
        var ambiguous = await vm.PlanSourceRelinkAsync(fixture.Source.Id, [fixture.Files[0], duplicate]);
        Assert.Empty(ambiguous.Matches); Assert.Single(ambiguous.Ambiguous); Assert.Single(ambiguous.Missing);
        var plan = await vm.PlanSourceRelinkAsync(fixture.Source.Id, [fixture.Files[0]]);
        Assert.Single(plan.Matches); Assert.Single(plan.Missing);
        var report = await vm.RelinkSourceAsync(plan, "content://partial", TestContext.Current.CancellationToken);
        Assert.Equal(1, report.Relinked); Assert.Equal(1, report.Missing); Assert.Equal(2, vm.Photos.Count);
        Assert.True(File.Exists(Assert.Single(vm.Photos, p => p.IsSelected).Path)); Assert.False(File.Exists(Assert.Single(vm.Photos, p => !p.IsSelected).Path));
    }
    [AvaloniaFact]
    public async Task CancellationAfterOneStreamWasCopiedRollsBackAndRemovesStaging()
    {
        using var folder = new TestFolder(); var fixture = await Fixture(folder);
        await using var vm = new MobileWorkspace(folder.File("mobile")); await vm.OpenProjectAsync(fixture.Project);
        var paths = vm.Photos.ToDictionary(p => p.Id, p => p.Path);
        using var cancellation = new CancellationTokenSource();
        var files = fixture.Files.ToArray(); files[1] = files[1] with { Open = _ => { cancellation.Cancel(); throw new OperationCanceledException(cancellation.Token); } };
        var plan = await vm.PlanSourceRelinkAsync(fixture.Source.Id, files);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => vm.RelinkSourceAsync(plan, "content://cancelled", cancellation.Token));
        Assert.All(vm.Photos, p => Assert.Equal(paths[p.Id], p.Path)); Assert.False(vm.Busy);
        Assert.Empty(Directory.GetDirectories(folder.File("mobile/Originals")));
    }

    [Fact]
    public async Task StalePhotoPathRollsBackSourceLocationAndAllReboundRows()
    {
        using var folder = new TestFolder(); var fixture = await Fixture(folder);
        await using var store = new ProjectStore(fixture.Project); await store.InitialiseAsync();
        var photos = await store.ReadPhotosAsync();
        var prepared = photos.Select(p => new PreparedRelink(new(p.Id, p.Path, p.RelativePath, p.Size, p.ContentHash), "new-private-path", p.Size, p.ContentHash!)).ToArray();
        prepared[1] = prepared[1] with { Expected = prepared[1].Expected with { Path = "stale-path" } };
        await Assert.ThrowsAsync<IOException>(() => store.RebindSourceFilesAsync(fixture.Source, "content://changed", prepared, TestContext.Current.CancellationToken));
        Assert.Equal(fixture.Source.Location, Assert.Single(await store.ReadSourcesAsync()).Location);
        Assert.Equal(photos.Select(p => p.Path), (await store.ReadPhotosAsync()).Select(p => p.Path));
    }

    [AvaloniaFact]
    public void PhoneRelinkConfirmationWrapsWithoutHorizontalOverflow()
    {
        var plan = new SourceRelinkPlan(new("source", "Transferred Wedding", "old"), [], ["Family/missing.jpg"], []);
        var view = new SourceRelinkReviewView(plan, 240);
        var scroll = new ScrollViewer { Content = view, MaxWidth = 296, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, AllowAutoHide = false };
        var window = new Window { Width = 320, Height = 350, Content = scroll }; window.Show(); window.UpdateLayout();
        try
        {
            Assert.True(view.Bounds.Width <= 240); Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1);
            Assert.True(view.Children.OfType<TextBlock>().Single(b => b.Name == "RelinkExplanation").Bounds.Height > 40);
            var cancel = view.Children.OfType<Button>().Last(); cancel.BringIntoView(); window.UpdateLayout();
            var position = cancel.TranslatePoint(default, window)!.Value;
            Assert.InRange(position.X, 0, 320 - cancel.Bounds.Width); Assert.InRange(position.Y, 0, 350 - cancel.Bounds.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task RelinkingRefreshesFailedMobileThumbnailAndClearsItsStaleError()
    {
        using var folder = new TestFolder(); var fixture = await Fixture(folder);
        await using var vm = new MobileWorkspace(folder.File("mobile")); await vm.OpenProjectAsync(fixture.Project);
        var view = new MobileView { DataContext = vm }; var window = new Window { Width = 360, Height = 760, Content = view }; window.Show(); window.UpdateLayout();
        try
        {
            var tile = view.GetVisualDescendants().OfType<MobileTile>().First(t => t.DataContext is Photo p && p.IsSelected);
            for (int i = 0; i < 100 && ToolTip.GetTip(tile) is not string; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
            Assert.Contains("Preview unavailable", ToolTip.GetTip(tile)?.ToString());
            var plan = await vm.PlanSourceRelinkAsync(fixture.Source.Id, fixture.Files);
            await vm.RelinkSourceAsync(plan, "content://restored", TestContext.Current.CancellationToken);
            for (int i = 0; i < 100 && tile.GetVisualDescendants().OfType<Image>().Single().Source is null; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
            Assert.NotNull(tile.GetVisualDescendants().OfType<Image>().Single().Source); Assert.Null(ToolTip.GetTip(tile));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task MobileOriginalExportSnapshotsGroupingOnUiThreadBeforeBackgroundPlanning()
    {
        using var folder = new TestFolder(); var fixture = await Fixture(folder);
        await using var vm = new MobileWorkspace(folder.File("mobile")); await vm.OpenProjectAsync(fixture.Project);
        var view = new MobileView { DataContext = vm }; var owner = new Window { Width = 360, Height = 760, Content = view }; owner.Show(); owner.UpdateLayout();
        Task? operation = null;
        try
        {
            var method = typeof(MobileView).GetMethod("ExportOriginalsAsync", BindingFlags.NonPublic | BindingFlags.Instance, [typeof(bool)])!;
            operation = (Task)method.Invoke(view, [true])!;
            for (int i = 0; i < 100 && owner.OwnedWindows.Count == 0; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            var dialog = Assert.Single(owner.OwnedWindows); dialog.UpdateLayout();
            var grouping = dialog.GetVisualDescendants().OfType<ExportGroupingControl>().Single();
            grouping.Organise.IsChecked = true; grouping.Picker.Options = new(CategoryMode.ParentFolder);
            dialog.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Continue")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (int i = 0; i < 100 && !operation.IsCompleted && !owner.OwnedWindows.Any(w => w.GetVisualDescendants().OfType<CopyConflictReview>().Any()); i++) await Task.Delay(20, TestContext.Current.CancellationToken);
            if (operation.IsFaulted) await operation;
            var reviewWindow = Assert.Single(owner.OwnedWindows);
            var review = reviewWindow.GetVisualDescendants().OfType<CopyConflictReview>().Single();
            Assert.Equal("Family/keep.jpg", Assert.Single(review.CurrentPlan.Entries).ProposedPath);
            reviewWindow.Close(); await operation;
        }
        finally
        {
            foreach (var dialog in owner.OwnedWindows.ToArray()) dialog.Close();
            if (operation is not null) { try { await operation; } catch { } }
            owner.Close();
        }
    }

    [Fact]
    public async Task ThumbnailCacheRefreshesWhenContentHashChangesDespiteMatchingSizeAndTimestamp()
    {
        using var folder = new TestFolder(); var photo = folder.Image("red.jpg", SkiaSharp.SKColors.Red); var other = folder.Image("blue.jpg", SkiaSharp.SKColors.Blue);
        byte[] red = await File.ReadAllBytesAsync(photo.Path, TestContext.Current.CancellationToken), blue = await File.ReadAllBytesAsync(other.Path, TestContext.Current.CancellationToken);
        int size = Math.Max(red.Length, blue.Length); Array.Resize(ref red, size); Array.Resize(ref blue, size);
        photo.Size = size; photo.ContentHash = Convert.ToHexString(SHA256.HashData(red)); await File.WriteAllBytesAsync(photo.Path, red, TestContext.Current.CancellationToken);
        var images = new ImageService(folder.File("cache")); _ = await images.ThumbnailAsync(photo, 80, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(photo.Path, blue, TestContext.Current.CancellationToken); photo.ContentHash = Convert.ToHexString(SHA256.HashData(blue));
        using var result = SkiaSharp.SKBitmap.Decode(await images.ThumbnailAsync(photo, 80, TestContext.Current.CancellationToken));
        Assert.True(result.GetPixel(4, 4).Blue > 200); Assert.True(result.GetPixel(4, 4).Red < 50);
    }

}
