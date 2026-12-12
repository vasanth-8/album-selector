using AlbumSelector.Core;
using AlbumSelector.Services;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace AlbumSelector.Tests;

public class DriveTests
{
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
