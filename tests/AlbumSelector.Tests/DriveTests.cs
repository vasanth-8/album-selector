using AlbumSelector.Core;
using AlbumSelector.Services;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace AlbumSelector.Tests;

public class DriveTests
{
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
