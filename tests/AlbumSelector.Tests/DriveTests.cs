using AlbumSelector.Core;
using AlbumSelector.Services;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;
using AlbumSelector.App;
using Avalonia.Headless.XUnit;

namespace AlbumSelector.Tests;

public class DriveTests
{
    [Fact]
    public async Task WindowsProtectedDesktopConfigurationReadsWithoutPlaintextJsonAndRejectsCorruption()
    {
        if (!OperatingSystem.IsWindows()) return; // DPAPI integration is Windows-specific.
        using var folder = new TestFolder(); string path = folder.File("google-oauth-client.bin");
        const string json = """{"installed":{"client_id":"fixture-desktop-client","client_secret":"fixture-secret"}}""";
        byte[] encrypted = System.Security.Cryptography.ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null,
            System.Security.Cryptography.DataProtectionScope.CurrentUser);
        await File.WriteAllBytesAsync(path, encrypted, TestContext.Current.CancellationToken);
        Assert.DoesNotContain("fixture-secret", Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)));
        Assert.Equal(new OAuthConfig("fixture-desktop-client", "fixture-secret"), await GoogleDriveService.ReadConfigurationAsync(path, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(folder.Path, "*.json"));
        await File.WriteAllBytesAsync(path, Encoding.UTF8.GetBytes("corrupt fixture-secret"), TestContext.Current.CancellationToken);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => GoogleDriveService.ReadConfigurationAsync(path, TestContext.Current.CancellationToken));
        Assert.Contains("not configured", failure.Message); Assert.DoesNotContain("fixture-secret", failure.Message);
    }

    [AvaloniaFact]
    public async Task DriveViewerPreloadsOnlyNeighborsAndNavigationReusesTheirDownload()
    {
        using var folder = new TestFolder(); string project = folder.File("neighbors.albumproject");
        using var bitmap = new SkiaSharp.SKBitmap(320, 180); using var encoded = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 85);
        var downloads = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        using var client = new HttpClient(new MockHandler(request =>
        {
            if (request.RequestUri!.Host == "www.googleapis.com") downloads.AddOrUpdate(request.RequestUri.AbsolutePath.Split('/').Last(), 1, (_, count) => count + 1);
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(encoded.ToArray()) };
        }));
        var source = new PhotoSource("public-drive:neighbors", "Public", "https://drive.google.com/drive/folders/album", "drive-public");
        await using (var store = new ProjectStore(project))
        {
            await store.InitialiseAsync(); await store.AddSourceAsync(source);
            await store.UpsertPhotosAsync(Enumerable.Range(0, 5).Select(i => new Photo { Id = $"neighbor{i}", DriveId = $"id{i}", SourceId = source.Id, RelativePath = $"{i}.jpg", ThumbnailUrl = "https://images.googleusercontent.com/thumbnail" }));
        }
        var drive = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" }; var vm = new MainViewModel(new UserPreferences { HdPreview = false }, drive);
        try
        {
            await vm.OpenProjectAsync(project); vm.Current = vm.Visible[2];
            for (int i = 0; !drive.HasCachedPreview(vm.Current) && i < 200; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            vm.SetAdjacentPreloading(true);
            for (int i = 0; (!drive.HasCachedPreview(vm.Visible[1]) || !drive.HasCachedPreview(vm.Visible[3])) && i < 200; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Equal(3, downloads.Count); Assert.False(downloads.ContainsKey("id0")); Assert.False(downloads.ContainsKey("id4"));
            vm.Current = vm.Visible[3];
            for (int i = 0; !vm.PreviewStatus.StartsWith(vm.Current.Summary) && i < 200; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Equal(1, downloads["id3"]); Assert.Equal(320, vm.Current.Width);
            vm.SetAdjacentPreloading(false); Assert.True(drive.HasCachedPreview(vm.Current)); Assert.False(drive.HasCachedPreview(vm.Visible[2]));
        }
        finally { await vm.DisposeAsync(); }
    }
    [Fact]
    public async Task DrivePreviewCacheReusesDownloadsAndRetainsOnlyThreeImages()
    {
        using var folder = new TestFolder(); using var bitmap = new SkiaSharp.SKBitmap(320, 180);
        using var encoded = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 85); int downloads = 0;
        using var client = new HttpClient(new MockHandler(_ => { downloads++; return new(HttpStatusCode.OK) { Content = new ByteArrayContent(encoded.ToArray()) }; }));
        var drive = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" }; var images = new ImageService(folder.File("cache"));
        Photo P(string id) => new() { SourceId = "public-drive:cache-test", DriveId = id, Id = id };
        foreach (string id in new[] { "one", "two", "three" }) await drive.PreviewAsync(P(id), images, default);
        var cached = P("three"); await drive.PreviewAsync(cached, images, default); Assert.Equal(3, downloads); Assert.Equal(320, cached.Width);
        await drive.PreviewAsync(P("four"), images, default); Assert.False(drive.HasCachedPreview(P("one")));
        await drive.PreviewAsync(P("one"), images, default); Assert.Equal(5, downloads);
        drive.ClearPreviewCache(); Assert.False(drive.HasCachedPreview(P("one")));
    }
    private sealed class AsyncHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => reply(request).WaitAsync(cancellationToken);
    }

    [AvaloniaFact]
    public async Task PreviewShowsThumbnailBeforeOriginalAndPersistsOriginalDimensions()
    {
        using var folder = new TestFolder(); string project = folder.File("progressive.albumproject");
        using var small = new SkiaSharp.SKBitmap(160, 100); using var large = new SkiaSharp.SKBitmap(1800, 1200);
        using var thumb = small.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90); using var original = large.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90);
        var finish = new TaskCompletionSource<HttpResponseMessage>();
        using var client = new HttpClient(new AsyncHandler(request => request.RequestUri!.Host == "www.googleapis.com" ? finish.Task
            : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(thumb.ToArray()) })));
        var source = new PhotoSource("public-drive:progressive", "Public", "https://drive.google.com/drive/folders/album", "drive-public");
        var photo = new Photo { Id = "progressive:image", SourceId = source.Id, DriveId = "image", RelativePath = "one.jpg", ThumbnailUrl = "https://images.googleusercontent.com/thumbnail" };
        await using (var store = new ProjectStore(project)) { await store.InitialiseAsync(); await store.AddSourceAsync(source); await store.UpsertPhotosAsync([photo]); }
        var drive = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" }; var vm = new MainViewModel(drive: drive);
        try
        {
            await vm.OpenProjectAsync(project); vm.Current = vm.All.Single();
            for (int i = 0; vm.Preview is null && i < 100; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.NotNull(vm.Preview); Assert.Equal(160, vm.Preview.PixelSize.Width); Assert.Contains("sharper", vm.PreviewStatus);
            finish.SetResult(new(HttpStatusCode.OK) { Content = new ByteArrayContent(original.ToArray()) });
            for (int i = 0; (vm.Preview?.PixelSize.Width != 1280 || vm.Current.Width != 1800) && i < 200; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Equal(1280, vm.Preview!.PixelSize.Width); Assert.Equal(1800, vm.Current.Width); Assert.Equal(1200, vm.Current.Height);
            Assert.DoesNotContain("0 × 0", vm.PreviewStatus);
        }
        finally { await vm.DisposeAsync(); }
        await using var reopened = new ProjectStore(project); await reopened.InitialiseAsync();
        var saved = Assert.Single(await reopened.ReadPhotosAsync()); Assert.Equal(1800, saved.Width); Assert.Equal(1200, saved.Height);
    }
    [AvaloniaFact]
    public async Task SavedDriveProjectReconnectsRepairsDuplicatesAndRepeatedLinksPreserveSelections()
    {
        using var folder = new TestFolder(); string project = folder.File("saved.albumproject"), config = folder.File("oauth.json");
        await File.WriteAllTextAsync(config, """{"ClientId":"test-client"}""");
        string link = "https://drive.google.com/drive/folders/album";
        await using (var store = new ProjectStore(project))
        {
            await store.InitialiseAsync();
            await store.AddSourceAsync(new("s1", "Album", link, "drive")); await store.AddSourceAsync(new("s2", "Album", link, "drive"));
            Photo[] duplicates = [new() { Id = "s1:p", SourceId = "s1", DriveId = "p", RelativePath = "one.jpg", IsSelected = true, Rating = 4, Tags = "first" },
                new() { Id = "s2:p", SourceId = "s2", DriveId = "p", RelativePath = "one.jpg", IsFavourite = true, Tags = "second" }];
            await store.UpsertPhotosAsync(duplicates); await store.SaveReviewAsync(duplicates);
        }
        using var client = new HttpClient(new MockHandler(request =>
        {
            Assert.NotNull(request.Headers.Authorization);
            return request.RequestUri!.AbsolutePath.EndsWith("/album") ? Json("""{"name":"Album","mimeType":"application/vnd.google-apps.folder"}""")
                : Json("""{"files":[{"id":"p","name":"one.jpg","mimeType":"image/jpeg"},{"id":"new","name":"two.jpg","mimeType":"image/jpeg"}]}""");
        }));
        var drive = new GoogleDriveService(client, new MemoryCredentials()); var vm = new MainViewModel(drive: drive, driveConfigurationFile: config);
        try
        {
            await vm.OpenProjectAsync(project); Assert.True(drive.IsConnected); var survivor = Assert.Single(vm.All);
            Assert.True(survivor.IsSelected); Assert.True(survivor.IsFavourite); Assert.Equal(4, survivor.Rating); Assert.Contains("First", survivor.Tags); Assert.Contains("Second", survivor.Tags);
            Assert.Single(Directory.GetFiles(folder.Path, "*.bak"));
            await vm.OpenDriveLinkAsync(link); await vm.OpenDriveLinkAsync(link); await vm.RefreshSourcesAsync();
            Assert.Equal(2, vm.All.Count); Assert.Equal(2, vm.All.Select(p => p.DriveId).Distinct().Count()); Assert.True(survivor.IsSelected);
            await vm.FlushAsync();
        }
        finally { await vm.DisposeAsync(); }
        await using var reopened = new ProjectStore(project); await reopened.InitialiseAsync(); Assert.Equal(2, (await reopened.ReadPhotosAsync()).Count);
    }

    [Fact]
    public async Task AuthenticatedExpiredThumbnailRefreshesWithoutReimporting()
    {
        using var folder = new TestFolder(); var config = folder.File("oauth.json"); await File.WriteAllTextAsync(config, """{"ClientId":"test-client"}""");
        using var client = new HttpClient(new MockHandler(request =>
        {
            Assert.NotNull(request.Headers.Authorization);
            if (request.RequestUri!.Host == "www.googleapis.com") return Json("""{"thumbnailLink":"https://images.googleusercontent.com/new"}""");
            return request.RequestUri.AbsolutePath == "/old" ? new(HttpStatusCode.Forbidden) : new(HttpStatusCode.OK) { Content = new ByteArrayContent([42]) };
        }));
        var drive = new GoogleDriveService(client, new MemoryCredentials()); await drive.ConnectAsync(config, default);
        Assert.Equal(new byte[] { 42 }, await drive.ThumbnailAsync(new() { DriveId = "p", ThumbnailUrl = "https://images.googleusercontent.com/old" }, default));
    }
    [Fact]
    public async Task LargeDrivePreviewDecodesOriginalInsteadOfSmallThumbnail()
    {
        using var folder = new TestFolder();
        using var bitmap = new SkiaSharp.SKBitmap(1800, 1200);
        using var canvas = new SkiaSharp.SKCanvas(bitmap); canvas.Clear(SkiaSharp.SKColors.CornflowerBlue);
        using var encoded = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90); int originals = 0;
        using var client = new HttpClient(new MockHandler(request =>
        {
            Assert.Contains("alt=media", request.RequestUri!.Query); originals++;
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(encoded.ToArray()) };
        }));
        var service = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" };
        var preview = await service.PreviewAsync(new Photo { SourceId = "public-drive:s", DriveId = "image", ThumbnailUrl = "https://images.googleusercontent.com/tiny" }, new ImageService(folder.File("cache")), default);
        using var decoded = SkiaSharp.SKBitmap.Decode(preview);
        Assert.Equal(1800, decoded.Width); Assert.Equal(1200, decoded.Height); Assert.Equal(1, originals);
    }
    [Fact]
    public async Task DownloadedDesktopOAuthJsonIsAcceptedAndWebClientsAreExplained()
    {
        using var folder = new TestFolder(); var path = folder.File("desktop.json");
        await File.WriteAllTextAsync(path, """{"installed":{"client_id":"test-client","client_secret":"test-secret","redirect_uris":["http://localhost"]}}""");
        Assert.Equal(new OAuthConfig("test-client", "test-secret"), await GoogleDriveService.ReadConfigurationAsync(path));
        await File.WriteAllTextAsync(path, """{"web":{"client_id":"web-client","client_secret":"private-secret"}}""");
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => GoogleDriveService.ReadConfigurationAsync(path));
        Assert.Contains("Desktop app", failure.Message); Assert.DoesNotContain("private-secret", failure.Message);
    }

    [Fact]
    public async Task OpenPublicDriveLinkDoesNotInvokeLogin()
    {
        int calls = 0;
        using var client = new HttpClient(new MockHandler(request =>
        {
            calls++; Assert.Null(request.Headers.Authorization);
            return request.RequestUri!.AbsolutePath.EndsWith("/parent")
                ? Json("""{"name":"Public album","mimeType":"application/vnd.google-apps.folder"}""") : Json("""{"files":[]}""");
        }));
        var service = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" };
        var imported = await service.ImportLinkAsync("https://drive.google.com/drive/folders/parent", _ => throw new Exception("No login expected"));
        Assert.Equal("drive-public", imported.Source.Kind); Assert.Equal("Public album", imported.Source.Name); Assert.Empty(imported.Photos); Assert.Equal(2, calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RestrictedLinkAuthenticatesOnceThenRetriesTheExactLink(bool isFolder)
    {
        using var folder = new TestFolder(); var config = folder.File("oauth.json"); await File.WriteAllTextAsync(config, """{"installed":{"client_id":"test-client"}}""");
        int logins = 0, publicRequests = 0, authenticatedRequests = 0;
        using var client = new HttpClient(new MockHandler(request =>
        {
            Assert.Equal("parent/key", request.Headers.GetValues("X-Goog-Drive-Resource-Keys").Single());
            if (request.Headers.Authorization is null) { publicRequests++; return new(HttpStatusCode.NotFound); }
            authenticatedRequests++; Assert.False(request.Headers.Contains("X-Goog-Api-Key"));
            return request.RequestUri!.AbsolutePath.EndsWith("/parent")
                ? isFolder ? Json("""{"id":"parent","name":"Private album","mimeType":"application/vnd.google-apps.folder"}""")
                    : Json("""{"id":"parent","name":"one.jpg","mimeType":"image/jpeg"}""")
                : Json("""{"files":[{"id":"photo","name":"one.jpg","mimeType":"image/jpeg"}]}""");
        }));
        var service = new GoogleDriveService(client, new MemoryCredentials()) { PublicApiKey = "test-key" };
        string link = isFolder ? "https://drive.google.com/drive/folders/parent?resourcekey=key" : "https://drive.google.com/file/d/parent/view?resourcekey=key";
        var imported = await service.ImportLinkAsync(link, async ct => { logins++; await service.ConnectAsync(config, ct); });
        Assert.Equal(1, logins); Assert.Equal(1, publicRequests); Assert.Equal(2, authenticatedRequests); Assert.Equal("drive", imported.Source.Kind);
        Assert.Equal(link, imported.Source.Location); Assert.False(GoogleDriveService.IsPublic(Assert.Single(imported.Photos)));
    }

    [Theory]
    [InlineData("accessNotConfigured")]
    [InlineData("dailyLimitExceeded")]
    [InlineData("API_KEY_SERVICE_BLOCKED")]
    public async Task ApiConfigurationOrQuotaErrorsDoNotTriggerPointlessSignIn(string reason)
    {
        using var client = new HttpClient(new MockHandler(_ => new(HttpStatusCode.Forbidden)
        { Content = new StringContent(JsonSerializer.Serialize(new { error = new { errors = new[] { new { reason } } } })) }));
        var service = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" };
        await Assert.ThrowsAsync<HttpRequestException>(() => service.ImportLinkAsync("https://drive.google.com/drive/folders/parent", _ => throw new Exception("No login expected")));
    }

    [Fact]
    public async Task MissingPublicKeyUsesConfiguredOAuthWithoutAskingForAnApiKey()
    {
        using var folder = new TestFolder(); var config = folder.File("oauth.json"); await File.WriteAllTextAsync(config, """{"ClientId":"test-client"}"""); int logins = 0;
        using var client = new HttpClient(new MockHandler(request =>
        {
            Assert.NotNull(request.Headers.Authorization);
            return request.RequestUri!.AbsolutePath.EndsWith("/parent") ? Json("""{"name":"Album","mimeType":"application/vnd.google-apps.folder"}""") : Json("""{"files":[]}""");
        }));
        var service = new GoogleDriveService(client, new MemoryCredentials());
        var imported = await service.ImportLinkAsync("https://drive.google.com/drive/folders/parent", async ct => { logins++; await service.ConnectAsync(config, ct); });
        Assert.Equal(1, logins); Assert.Equal("drive", imported.Source.Kind);
    }

    [Fact]
    public async Task CancellingLoginDoesNotRetryTheLinkOrReturnAPartialImport()
    {
        using var client = new HttpClient(new MockHandler(_ => new(HttpStatusCode.NotFound)));
        var service = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" };
        await Assert.ThrowsAsync<OperationCanceledException>(() => service.ImportLinkAsync("https://drive.google.com/drive/folders/parent", _ => throw new OperationCanceledException()));
    }
    private sealed class NoCredentials : ICredentialStore
    {
        public Task SaveAsync(string value) => throw new Exception("Public access must not save OAuth tokens.");
        public Task<string?> ReadAsync() => throw new Exception("Public access must not read OAuth tokens.");
        public Task DeleteAsync() => throw new Exception("Public access must not alter OAuth tokens.");
    }

    [Fact]
    public async Task PublicFolderRecursesPaginatesAndPreservesAccessThroughProjectAndExport()
    {
        using var folder = new TestFolder(); int pages = 0, downloads = 0, thumbnails = 0;
        byte[] original = [1, 10, 20, 30];
        using var client = new HttpClient(new MockHandler(request =>
        {
            Assert.Null(request.Headers.Authorization);
            if (request.RequestUri!.Host == "images.googleusercontent.com")
            {
                Assert.False(request.Headers.Contains("X-Goog-Api-Key")); thumbnails++;
                return new(HttpStatusCode.OK) { Content = new ByteArrayContent([8, 9]) };
            }
            Assert.Equal("test-api-key", request.Headers.GetValues("X-Goog-Api-Key").Single());
            if (request.RequestUri.Query.Contains("alt=media"))
            {
                Assert.Equal("image1/image-key", request.Headers.GetValues("X-Goog-Drive-Resource-Keys").Single()); downloads++;
                return new(HttpStatusCode.OK) { Content = new ByteArrayContent(original) };
            }
            pages++;
            Assert.Contains("supportsAllDrives=true", request.RequestUri.Query);
            Assert.Contains("includeItemsFromAllDrives=true", request.RequestUri.Query);
            string query = Uri.UnescapeDataString(request.RequestUri.Query);
            if (query.Contains("'child'"))
            {
                Assert.Equal("child/child-key", request.Headers.GetValues("X-Goog-Drive-Resource-Keys").Single());
                return Json("""{"files":[{"id":"image1","name":"photo.jpg","mimeType":"image/jpeg","size":"4","resourceKey":"image-key","thumbnailLink":"https://images.googleusercontent.com/preview"}]}""");
            }
            Assert.Equal("parent/parent-key", request.Headers.GetValues("X-Goog-Drive-Resource-Keys").Single());
            return query.Contains("pageToken=next") ? Json("""{"files":[{"id":"text","name":"ignore.txt","mimeType":"text/plain"}]}""")
                : Json("""{"nextPageToken":"next","files":[{"id":"child","name":"Wedding","mimeType":"application/vnd.google-apps.folder","resourceKey":"child-key"}]}""");
        }));
        var service = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-api-key" };
        var source = new PhotoSource("public-drive:source", "Public", "https://drive.google.com/drive/folders/parent?resourcekey=parent-key", "drive-public");
        var photos = new List<Photo>(); await foreach (var p in service.ScanAsync(source)) photos.Add(p);
        Assert.Equal(3, pages); var photo = Assert.Single(photos); Assert.Equal("Wedding/photo.jpg", photo.RelativePath); photo.IsSelected = true;
        string project = folder.File("public.albumproject");
        await using (var store = new ProjectStore(project))
        {
            await store.InitialiseAsync(); await store.AddSourceAsync(source); await store.UpsertPhotosAsync(photos); await store.SaveReviewAsync(photos);
        }
        await using (var reopened = new ProjectStore(project))
        {
            await reopened.InitialiseAsync(); photo = Assert.Single(await reopened.ReadPhotosAsync());
            Assert.Equal(source, Assert.Single(await reopened.ReadSourcesAsync())); Assert.True(photo.IsSelected); Assert.True(GoogleDriveService.IsPublic(photo));
        }
        // A fresh service represents relaunch: no OAuth session or in-memory source registration.
        var fresh = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-api-key" };
        Assert.Equal(new byte[] { 8, 9 }, await fresh.ThumbnailAsync(photo, default));
        string target = folder.File("export");
        var plan = await CopyExportPlanner.PlanAsync(target, [photo], new(CategoryMode.Flat), remote: fresh);
        var report = await PlannedCopyExporter.ExecuteAsync(plan.Confirm(), remote: fresh);
        Assert.Equal(1, report.Copied); Assert.Equal(0, report.Failed);
        Assert.Equal(original, await File.ReadAllBytesAsync(Path.Combine(target, "photo.jpg")));
        Assert.DoesNotContain("test-api-key", await File.ReadAllTextAsync(report.ManifestPath!));
        Assert.Equal(1, thumbnails); Assert.Equal(1, downloads); Assert.False(fresh.IsConnected);
    }

    [Fact]
    public async Task PublicSingleImageUsesResourceKeyAndNoOAuth()
    {
        using var client = new HttpClient(new MockHandler(request =>
        {
            Assert.Null(request.Headers.Authorization); Assert.Contains("/files/image1?", request.RequestUri!.AbsoluteUri);
            Assert.Equal("image1/key", request.Headers.GetValues("X-Goog-Drive-Resource-Keys").Single());
            return Json("""{"id":"image1","name":"one.jpg","mimeType":"image/jpeg"}""");
        }));
        var service = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" };
        var photos = new List<Photo>(); await foreach (var p in service.ScanAsync(new("public-drive:s", "Public", "https://drive.google.com/file/d/image1/view?resourcekey=key", "drive-public"))) photos.Add(p);
        Assert.Equal("key", Assert.Single(photos).ResourceKey);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task PublicPrivateOrRevokedLinksFailWithoutOAuthFallback(HttpStatusCode status)
    {
        using var client = new HttpClient(new MockHandler(_ => new(status)));
        var service = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" };
        var error = await Assert.ThrowsAsync<HttpRequestException>(async () =>
        { await foreach (var p in service.ScanAsync(new("public-drive:s", "Public", "https://drive.google.com/drive/folders/parent", "drive-public"))) { } });
        Assert.Equal(status, error.StatusCode); Assert.Contains("Anyone with the link", error.Message); Assert.DoesNotContain("test-key", error.Message);
    }

    [Fact]
    public async Task PublicThumbnailRejectsUnexpectedHostsBeforeSendingAnything()
    {
        using var client = new HttpClient(new MockHandler(_ => throw new Exception("No request expected")));
        var service = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" };
        await Assert.ThrowsAsync<IOException>(() => service.ThumbnailAsync(new() { SourceId = "public-drive:s", ThumbnailUrl = "https://example.com/image" }, default));
    }

    [Fact]
    public async Task ExpiredPublicThumbnailRefreshesMetadataWithoutSignIn()
    {
        int calls = 0;
        using var client = new HttpClient(new MockHandler(request =>
        {
            calls++; Assert.Null(request.Headers.Authorization);
            if (request.RequestUri!.Host == "www.googleapis.com")
            {
                Assert.Equal("image/key", request.Headers.GetValues("X-Goog-Drive-Resource-Keys").Single());
                return Json("""{"thumbnailLink":"https://images.googleusercontent.com/new"}""");
            }
            Assert.False(request.Headers.Contains("X-Goog-Api-Key"));
            return request.RequestUri.AbsolutePath == "/old" ? new(HttpStatusCode.Forbidden) : new(HttpStatusCode.OK) { Content = new ByteArrayContent([42]) };
        }));
        var service = new GoogleDriveService(client, new NoCredentials()) { PublicApiKey = "test-key" };
        var photo = new Photo { SourceId = "public-drive:s", DriveId = "image", ResourceKey = "key", ThumbnailUrl = "https://images.googleusercontent.com/old" };
        Assert.Equal(new byte[] { 42 }, await service.ThumbnailAsync(photo, default)); Assert.Equal(3, calls);
    }

    [Theory]
    [InlineData("key\r\nInjected: header")]
    [InlineData("{\"ApiKey\":\"key\"}")]
    public void InvalidPublicKeysAreRejectedWithoutEchoingThem(string key)
    {
        var error = Assert.Throws<FormatException>(() => GoogleDriveService.ValidatePublicApiKey(key));
        Assert.DoesNotContain(key, error.Message);
    }
    private sealed class MemoryCredentials : ICredentialStore
    {
        private string? value = JsonSerializer.Serialize(new OAuthTokens("mock-access-token", "mock-refresh", DateTime.UtcNow.AddHours(1)));
        public Task SaveAsync(string text) { value = text; return Task.CompletedTask; }
        public Task<string?> ReadAsync() => Task.FromResult(value);
        public Task DeleteAsync() { value = null; return Task.CompletedTask; }
    }
    private sealed class MockHandler(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(reply(request));
    }
    private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task DrivePaginationUsesAllDrivesFlagsAndAuthorization()
    {
        using var folder = new TestFolder(); var config = folder.File("config.json"); await File.WriteAllTextAsync(config, "{\"ClientId\":\"mock-client\"}"); int calls = 0;
        using var client = new HttpClient(new MockHandler(request =>
        {
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Contains("supportsAllDrives=true", request.RequestUri!.Query); Assert.Contains("includeItemsFromAllDrives=true", request.RequestUri.Query);
            return ++calls == 1 ? Json("{\"nextPageToken\":\"page2\",\"files\":[{\"id\":\"photo1\",\"name\":\"one.jpg\",\"mimeType\":\"image/jpeg\",\"size\":\"100\"}]}")
                : Json("{\"files\":[{\"id\":\"photo2\",\"name\":\"two.jpg\",\"mimeType\":\"image/jpeg\",\"size\":\"200\"}]}");
        }));
        var service = new GoogleDriveService(client, new MemoryCredentials()); await service.ConnectAsync(config, default);
        var photos = new List<Photo>(); await foreach (var p in service.ScanAsync(new("s", "Drive", "root", "drive"))) photos.Add(p);
        Assert.Equal(2, calls); Assert.Equal(2, photos.Count); Assert.Equal("photo2", photos[1].DriveId);
    }
    [Fact]
    public async Task DriveRetriesRateLimitsAndReportsPermissions()
    {
        using var folder = new TestFolder(); var config = folder.File("config.json"); await File.WriteAllTextAsync(config, "{\"ClientId\":\"mock-client\"}"); int calls = 0;
        using var client = new HttpClient(new MockHandler(_ => ++calls == 1 ? new((HttpStatusCode)429) : new(HttpStatusCode.Forbidden)));
        var service = new GoogleDriveService(client, new MemoryCredentials()); await service.ConnectAsync(config, default);
        await Assert.ThrowsAsync<HttpRequestException>(async () => { await foreach (var p in service.ScanAsync(new("s", "Drive", "root", "drive"))) { } });
        Assert.Equal(2, calls);
    }
    [Fact]
    public async Task MissingConfigurationDoesNotAttemptAuthentication()
    {
        using var folder = new TestFolder(); using var client = new HttpClient(new MockHandler(_ => throw new InvalidOperationException("No requests expected")));
        var service = new GoogleDriveService(client, new MemoryCredentials());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConnectAsync(folder.File("missing.json"), default));
        Assert.Contains("not configured", error.Message);
    }
}
