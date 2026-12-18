using AlbumSelector.Core;
using AlbumSelector.Mobile;
using AlbumSelector.Services;
using Avalonia.Headless.XUnit;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia;
using AlbumSelector.ExportUI;
using Avalonia.VisualTree;
using System.Net;
using System.Text.Json;
using System.Collections.Specialized;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class MobileParityTests
{
    [AvaloniaFact]
    public async Task SharedPreviewSwipesNavigateAtFitAndTouchDragsPanWhenZoomed()
    {
        using var folder = new TestFolder(); var photo = folder.Image(); using var bitmap = new Avalonia.Media.Imaging.Bitmap(photo.Path);
        var viewport = new PhotoViewport { Source = bitmap }; var moves = new List<int>(); viewport.EnableSwipeNavigation(moves.Add);
        var window = new Window { Width = 360, Height = 640, Content = viewport };
        try
        {
            window.Show(); window.UpdateLayout(); await Task.Delay(40, TestContext.Current.CancellationToken);
            async Task Swipe(double start, double end)
            {
                var point = viewport.TranslatePoint(new Point(viewport.Bounds.Width * start, viewport.Bounds.Height / 2), window)!.Value;
                using var touch = window.TouchBegin(point);
                for (int i = 1; i <= 4; i++) { await Task.Delay(20, TestContext.Current.CancellationToken); window.TouchMove(touch, point + new Vector(viewport.Bounds.Width * (end - start) * i / 4, 0)); }
                window.TouchEnd(touch, point + new Vector(viewport.Bounds.Width * (end - start), 0));
                await Task.Delay(60, TestContext.Current.CancellationToken); window.UpdateLayout();
            }
            await Swipe(.8, .2); Assert.Equal(new[] { 1 }, moves);
            await Swipe(.2, .8); Assert.Equal(new[] { 1, -1 }, moves);
            viewport.ZoomAt(2, new Point(180, 300)); double before = viewport.Scroll.Offset.X;
            await Swipe(.8, .2); Assert.Equal(2, moves.Count); Assert.True(viewport.Scroll.Offset.X > before);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public async Task FolderScopeSeparatesSameNamedSourcesAndSiblingFoldersAndSurvivesUpdates()
    {
        using var folder = new TestFolder(); var image = folder.Image(); await using var vm = new MobileWorkspace(folder.File("workspace"));
        foreach (string id in new[] { "one", "two" })
        {
            var source = new PhotoSource(id, "Wedding", "content://" + id, "mobile-folder");
            foreach (string path in new[] { "Wedding/Candid/a.jpg", "Wedding/Traditional/b.jpg", "Wedding Extra/c.jpg", "Wedding/Candid /d.jpg" })
                await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, id + path, Path.GetFileName(path)), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default, source, path);
        }
        vm.CurrentFolder = new("one", "Wedding/Candid"); Assert.Equal("a.jpg", Assert.Single(vm.Visible).Name);
        Assert.NotEqual(vm.FolderLabel(new("one", "")), vm.FolderLabel(new("two", "")));
        Assert.Contains("Wedding/Candid", vm.ViewScope);
        await vm.BulkReviewAsync(vm.Visible, p => p.IsSelected = true); vm.Refresh();
        Assert.Equal(new PhotoFolderScope("one", "Wedding/Candid"), vm.CurrentFolder); Assert.Single(vm.Visible);
        vm.CurrentFolder = new("two", "Wedding"); Assert.Equal(3, vm.Visible.Count); Assert.All(vm.Visible, p => Assert.Equal("two", p.SourceId));
        var scopes = vm.AvailableFolders(); Assert.Contains(new PhotoFolderScope("two", "Wedding/Candid "), scopes);
        vm.CurrentFolder = new("one", "Wedding/Candid "); Assert.Equal("d.jpg", Assert.Single(vm.Visible).Name);
        vm.CurrentFolder = null; Assert.Equal(8, vm.Visible.Count);
    }
    [AvaloniaFact]
    public async Task MobileThumbnailShowsViewingKeepAndUnifiedBestChoiceWithoutReloadingTheImage()
    {
        using var folder = new TestFolder(); var image = folder.Image();
        await using var vm = new MobileWorkspace(folder.File("workspace"));
        var source = new PhotoSource("mobile-folder:ui", "Photos", "content://ui", "mobile-folder");
        foreach (string name in new[] { "one.jpg", "two.jpg" }) await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, name, name), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default, source, name);
        vm.Current = vm.Photos[0]; var view = new MobileView { DataContext = vm }; var window = new Window { Width = 420, Height = 900, Content = view };
        try
        {
            window.Show(); window.UpdateLayout();
            var tile = view.FindControl<ListBox>("Gallery")!.GetVisualDescendants().OfType<MobileTile>().First(t => ReferenceEquals(t.DataContext, vm.Current));
            var picture = tile.GetVisualDescendants().OfType<Image>().Single();
            for (int i = 0; picture.Source is null && i < 100; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.NotNull(picture.Source); var bitmap = picture.Source;
            TextBlock Badge(string name) => tile.GetVisualDescendants().OfType<TextBlock>().Single(b => b.Name == name);
            Assert.True(Badge("ViewingBadge").IsVisible); Assert.False(Badge("KeepBadge").IsVisible);
            await vm.BulkReviewAsync([vm.Current], p => { p.IsSelected = true; p.BestShotOverride = true; });
            vm.Photos[0].DuplicateGroup = vm.Photos[1].DuplicateGroup = "identical"; vm.Refresh();
            Assert.True(Badge("KeepBadge").IsVisible); Assert.True(Badge("BestChoiceBadge").IsVisible); Assert.DoesNotContain(tile.GetVisualDescendants().OfType<TextBlock>(), b => b.Name == "DuplicateBadge");
            Assert.Same(bitmap, picture.Source); vm.Navigate(1); Assert.False(Badge("ViewingBadge").IsVisible); Assert.True(Badge("KeepBadge").IsVisible);
            await Task.Delay(40, TestContext.Current.CancellationToken); window.UpdateLayout();
            Assert.Equal(0, view.FindControl<ScrollViewer>("Details")!.Offset.Y);
            using var preview = new MobilePreview(vm, () => { }); window.Content = preview; window.UpdateLayout();
            foreach (var button in preview.GetVisualDescendants().OfType<Button>().Where(b => b.Content is string && b is not CheckBox))
            {
                Assert.Equal(Avalonia.Media.Colors.White, Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(button.Foreground).Color);
                Assert.NotEqual(Avalonia.Media.Colors.Black, Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(button.Background).Color);
            }
            var actions = preview.GetVisualDescendants().OfType<Button>().Where(b => b.Content is string && b is not CheckBox).ToArray();
            Assert.Equal(6, actions.Length); Assert.All(actions, b => { Assert.Equal(40, b.Bounds.Height); Assert.InRange(Math.Abs(b.Bounds.Width - actions[0].Bounds.Width), 0, 1); });
        }
        finally { window.Close(); }
    }
    private sealed class NoCredentials : ICredentialStore
    {
        public Task<string?> ReadAsync() => throw new Exception("Native authorization must not load desktop credentials.");
        public Task SaveAsync(string value) => throw new Exception("Native tokens must not be persisted as desktop credentials.");
        public Task DeleteAsync() => Task.CompletedTask;
    }
    private sealed class Handler(byte[] jpeg) : HttpMessageHandler
    {
        public bool IncludeThird { get; set; }
        public string Modified { get; set; } = "2026-12-15T00:00:00Z";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            if (request.RequestUri!.Query.Contains("alt=media") || request.RequestUri.Host.EndsWith("googleusercontent.com"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(jpeg) });
            object payload = request.RequestUri.AbsolutePath.EndsWith("/album")
                ? new { name = "Drive album", mimeType = "application/vnd.google-apps.folder" }
                : new { files = new[] { new { id = "one", name = "one.jpg", mimeType = "image/jpeg", size = jpeg.Length.ToString(), thumbnailLink = "https://images.googleusercontent.com/one", modifiedTime = Modified }, new { id = "two", name = "two.jpg", mimeType = "image/jpeg", size = jpeg.Length.ToString(), thumbnailLink = "https://images.googleusercontent.com/two", modifiedTime = Modified }, new { id = "three", name = "three.jpg", mimeType = "image/jpeg", size = jpeg.Length.ToString(), thumbnailLink = "https://images.googleusercontent.com/three", modifiedTime = Modified } }.Take(IncludeThird ? 3 : 2) };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(payload)) });
        }
    }
    [AvaloniaFact]
    public async Task EquivalentDriveLinksKeepNewFilesInsideTheSelectedSource()
    {
        using var folder = new TestFolder(); var image = folder.Image(); using var handler = new Handler(await File.ReadAllBytesAsync(image.Path)); using var http = new HttpClient(handler);
        var drive = new GoogleDriveService(http, new NoCredentials()) { NativeAuthorization = _ => Task.FromResult("native-token") };
        await using var vm = new MobileWorkspace(folder.File("workspace"), drive);
        await vm.OpenDriveLinkAsync("https://drive.google.com/drive/folders/album?usp=sharing");
        var scope = new PhotoFolderScope(vm.Photos[0].SourceId, ""); vm.CurrentFolder = scope;
        await vm.BulkReviewAsync([vm.Photos[0]], p => p.IsSelected = true);
        handler.IncludeThird = true;
        await vm.OpenDriveLinkAsync("https://drive.google.com/drive/folders/album?resourcekey=key");
        Assert.Equal(3, vm.Visible.Count); Assert.Equal(scope, vm.CurrentFolder); Assert.Single(vm.Photos.Select(p => p.SourceId).Distinct());
        Assert.Single(vm.Photos, p => p.IsSelected);
        await vm.RefreshDriveAsync(); Assert.Equal(3, vm.Visible.Count); Assert.Equal(scope, vm.CurrentFolder);
    }
    [AvaloniaFact]
    public async Task FolderImportPreservesHierarchyDistinctReferencesAndReviewsAcrossReopen()
    {
        using var folder = new TestFolder(); var image = folder.Image(); string root = folder.File("workspace");
        var source = new PhotoSource("mobile-folder:fixture", "Wedding", "content://folder", "mobile-folder");
        var vm = new MobileWorkspace(root);
        try
        {
            foreach (string name in new[] { "Reception/Candid/photo.jpg", "Wedding/Traditional/photo.jpg" })
                await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://" + name, "photo.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default, source, name);
            Assert.Equal(2, vm.Photos.Count);
            Assert.Equal("Candid", CategoryMapper.Map(vm.Photos[0], new(CategoryMode.ParentFolder)));
            Assert.Equal("Reception/Candid", CategoryMapper.Map(vm.Photos[0], new(CategoryMode.Hierarchy)));
            await vm.BulkReviewAsync(vm.Photos, p => { p.IsSelected = true; p.Tags = "celebration"; });
            Assert.Equal(new long[] { 1, 2 }, vm.Photos.Select(p => p.SelectionOrder));
            vm.Search = "celebration"; Assert.Equal(2, vm.Visible.Count);
            await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://again", "photo.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default, source, "Reception/Candid/photo.jpg");
            Assert.Equal(2, vm.Photos.Count); Assert.All(vm.Photos, p => Assert.True(p.IsSelected));
            vm.Photos[0].Quality = 75; string? oldHash = vm.Photos[0].ContentHash;
            var replacement = folder.Image("changed.jpg", SkiaSharp.SKColors.Blue);
            await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://changed", "photo.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(replacement.Path)), default, source, "Reception/Candid/photo.jpg");
            Assert.Null(vm.Photos[0].Quality); Assert.NotEqual(oldHash, vm.Photos[0].ContentHash); Assert.True(vm.Photos[0].IsSelected);
        }
        finally { await vm.DisposeAsync(); }
        await using var restored = new MobileWorkspace(root); await restored.InitializeAsync();
        Assert.All(restored.Photos, p => { Assert.True(p.IsSelected); Assert.Equal("Celebration", p.Tags); Assert.NotEmpty(p.Category); });
    }
    [AvaloniaFact]
    public async Task DriveRefreshInvalidatesChangedQualityWithoutLosingReviewsAndCancelStopsAuthorization()
    {
        using var folder = new TestFolder(); var image = folder.Image(); using var handler = new Handler(await File.ReadAllBytesAsync(image.Path));
        using var http = new HttpClient(handler); var drive = new GoogleDriveService(http, new NoCredentials()) { NativeAuthorization = _ => Task.FromResult("native-token") };
        await using var vm = new MobileWorkspace(folder.File("workspace"), drive);
        await vm.OpenDriveLinkAsync("https://drive.google.com/drive/folders/album");
        await vm.BulkReviewAsync([vm.Photos[0]], p => p.IsSelected = true); vm.Mode = AnalysisMode.GeneralQuality; await vm.AnalyseAsync();
        Assert.All(vm.Photos, p => Assert.NotNull(p.Quality)); handler.Modified = "2026-12-16T00:00:00Z";
        await vm.RefreshDriveAsync(); Assert.Equal(2, vm.Photos.Count); Assert.Single(vm.Photos.Where(p => p.IsSelected)); Assert.All(vm.Photos, p => Assert.Null(p.Quality));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelledDrive = new GoogleDriveService(http, new NoCredentials()) { NativeAuthorization = async ct => { started.SetResult(); await Task.Delay(Timeout.Infinite, ct); return "unreachable"; } };
        await using var cancelled = new MobileWorkspace(folder.File("cancelled"), cancelledDrive);
        Task import = cancelled.OpenDriveLinkAsync("https://drive.google.com/drive/folders/album"); await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancelled.CancelCurrentTask(); await import.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(cancelled.Busy); Assert.Empty(cancelled.Photos); Assert.Contains("cancelled", cancelled.Status);
    }
    [AvaloniaFact]
    public async Task NativeDriveLinkReopenDuplicatesAnalysisAndOriginalExportPreserveReviews()
    {
        using var folder = new TestFolder(); var fixture = folder.Image(); byte[] jpeg = await File.ReadAllBytesAsync(fixture.Path);
        using var http = new HttpClient(new Handler(jpeg)); int signins = 0;
        GoogleDriveService Drive() => new(http, new NoCredentials()) { NativeAuthorization = _ => { signins++; return Task.FromResult("native-token"); } };
        string workspace = folder.File("workspace"); var vm = new MobileWorkspace(workspace, Drive());
        try
        {
            await vm.InitializeAsync(); await vm.OpenDriveLinkAsync("https://drive.google.com/drive/folders/album");
            Assert.Equal(2, vm.Photos.Count); Assert.Equal(1, signins);
            var scope = new PhotoFolderScope(vm.Photos[0].SourceId, ""); vm.CurrentFolder = scope;
            await vm.BulkReviewAsync([vm.Photos[0]], p => p.IsSelected = true);
            await vm.OpenDriveLinkAsync("https://drive.google.com/drive/folders/album"); await vm.RefreshDriveAsync();
            Assert.Equal(2, vm.Photos.Count); Assert.Single(vm.Photos.Where(p => p.IsSelected)); Assert.Equal(1, signins);
            Assert.Equal(scope, vm.CurrentFolder); Assert.Equal(2, vm.Visible.Count);
            await vm.FindDuplicatesAsync(); Assert.All(vm.Photos, p => Assert.True(vm.IsDuplicate(p)));
            vm.Mode = AnalysisMode.GeneralQuality; await vm.AnalyseAsync(); Assert.All(vm.Photos, p => Assert.NotNull(p.Quality));
            Assert.All(vm.Photos, p => Assert.StartsWith("https://drive.google.com", p.Path));
            var source = new OriginalPhotoSource(vm.Drive);
            var plan = await CopyExportPlanner.PlanAsync(folder.File("export"), vm.Photos.Where(p => p.IsSelected).ToArray(), new(CategoryMode.Flat), remote: source);
            var report = await PlannedCopyExporter.ExecuteAsync(plan.Confirm(), source); Assert.Equal(1, report.Copied);
            Assert.Equal(jpeg, await File.ReadAllBytesAsync(folder.File("export/one.jpg")));
        }
        finally { await vm.DisposeAsync(); }
        var restored = new MobileWorkspace(workspace, Drive());
        try
        {
            await restored.InitializeAsync(); await restored.RestoreDriveSessionAsync();
            Assert.True(restored.Drive.IsConnected); Assert.Single(restored.Photos.Where(p => p.IsSelected)); Assert.Equal(2, signins);
        }
        finally { await restored.DisposeAsync(); }
    }
    [AvaloniaFact]
    public async Task ReviewBulkUndoFiltersAndNewProjectArePersistentWithoutResettingTheGallery()
    {
        using var folder = new TestFolder(); var photo = folder.Image(); var vm = new MobileWorkspace(folder.File("workspace"));
        try
        {
            await vm.InitializeAsync(); await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://test/one", "one.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(photo.Path)), default);
            int resets = 0; vm.Visible.CollectionChanged += (_, e) => { if (e.Action == NotifyCollectionChangedAction.Reset) resets++; };
            await vm.BulkReviewAsync(vm.Visible, p => { p.IsSelected = true; p.IsFavourite = true; p.Category = "Candid"; });
            Assert.Equal(0, resets); Assert.True(vm.Photos[0].IsSelected);
            await vm.UndoAsync(); Assert.False(vm.Photos[0].IsSelected); await vm.RedoAsync(); Assert.True(vm.Photos[0].IsSelected);
            vm.Section = "Favourites"; Assert.Single(vm.Visible); vm.CategoryFilter = "Other"; Assert.Empty(vm.Visible); vm.CategoryFilter = null;
            string backup = folder.File("backup.albumproject"); await vm.BackupProjectAsync(backup); Assert.True(File.Exists(backup));
            await vm.NewProjectAsync(); Assert.Empty(vm.Photos); await vm.OpenProjectAsync(backup); Assert.True(Assert.Single(vm.Photos).IsSelected);
        }
        finally { await vm.DisposeAsync(); }
    }
}
