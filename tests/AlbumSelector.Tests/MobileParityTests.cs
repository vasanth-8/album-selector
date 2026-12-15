using AlbumSelector.Core;
using AlbumSelector.Mobile;
using AlbumSelector.Services;
using Avalonia.Headless.XUnit;
using Avalonia.Controls;
using Avalonia.VisualTree;
using System.Net;
using System.Text.Json;
using System.Collections.Specialized;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class MobileParityTests
{
    [AvaloniaFact]
    public async Task MobileThumbnailShowsViewingKeepBestAndDuplicateWithoutReloadingTheImage()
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
            Assert.True(Badge("KeepBadge").IsVisible); Assert.True(Badge("BestChoiceBadge").IsVisible); Assert.True(Badge("DuplicateBadge").IsVisible);
            Assert.Same(bitmap, picture.Source); vm.Navigate(1); Assert.False(Badge("ViewingBadge").IsVisible); Assert.True(Badge("KeepBadge").IsVisible);
            await Task.Delay(40, TestContext.Current.CancellationToken); window.UpdateLayout();
            Assert.Equal(0, view.FindControl<ScrollViewer>("Details")!.Offset.Y);
            using var preview = new MobilePreview(vm, () => { }); window.Content = preview; window.UpdateLayout();
            foreach (var button in preview.GetVisualDescendants().OfType<Button>().Where(b => b.Content is string))
            {
                Assert.Equal(Avalonia.Media.Colors.White, Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(button.Foreground).Color);
                Assert.NotEqual(Avalonia.Media.Colors.Black, Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(button.Background).Color);
            }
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
        public string Modified { get; set; } = "2026-12-15T00:00:00Z";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            if (request.RequestUri!.Query.Contains("alt=media") || request.RequestUri.Host.EndsWith("googleusercontent.com"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(jpeg) });
            object payload = request.RequestUri.AbsolutePath.EndsWith("/album")
                ? new { name = "Drive album", mimeType = "application/vnd.google-apps.folder" }
                : new { files = new[] { new { id = "one", name = "one.jpg", mimeType = "image/jpeg", size = jpeg.Length.ToString(), thumbnailLink = "https://images.googleusercontent.com/one", modifiedTime = Modified }, new { id = "two", name = "two.jpg", mimeType = "image/jpeg", size = jpeg.Length.ToString(), thumbnailLink = "https://images.googleusercontent.com/two", modifiedTime = Modified } } };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(payload)) });
        }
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
        Assert.All(restored.Photos, p => { Assert.True(p.IsSelected); Assert.Equal("celebration", p.Tags); Assert.NotEmpty(p.Category); });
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
            await vm.BulkReviewAsync([vm.Photos[0]], p => p.IsSelected = true);
            await vm.OpenDriveLinkAsync("https://drive.google.com/drive/folders/album"); await vm.RefreshDriveAsync();
            Assert.Equal(2, vm.Photos.Count); Assert.Single(vm.Photos.Where(p => p.IsSelected)); Assert.Equal(1, signins);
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
