using AlbumSelector.Services;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class UpdateTests
{
    [Theory]
    [InlineData("1.0.0", "1.0.0-beta.2", 1)]
    [InlineData("1.0.0-beta.10", "1.0.0-beta.2", 1)]
    [InlineData("1.0.0-alpha", "1.0.0-beta", -1)]
    [InlineData("1.0.0+abc", "1.0.0+def", 0)]
    [InlineData("2.0.0", "1.99.99", 1)]
    public void ComparesSemVerIncludingNumericPrereleaseIdentifiers(string a, string b, int expected) =>
        Assert.Equal(expected, Math.Sign(ReleaseUpdateService.CompareVersions(a, b)));
    [Fact]
    public async Task IOSNeverContactsExternalUpdateEndpoint()
    {
        using var client = new HttpClient(new NeverSend());
        Assert.Null(await new ReleaseUpdateService(client, "owner/repo").CheckAsync("0.3.0", "iOS", "arm64", "ipa"));
    }
    [Fact]
    public async Task DownloadRejectsForeignRepositoryAndInvalidChecksumBeforeNetwork()
    {
        using var client = new HttpClient(new NeverSend()); using var output = new MemoryStream();
        var package = new ReleasePackage("Windows", "x64", "exe", "setup.exe", 100, "bad", "10", "unsigned", "built");
        await Assert.ThrowsAsync<InvalidDataException>(() => new ReleaseUpdateService(client, "owner/repo").DownloadVerifiedAsync(
            new("0.4.0", new("https://github.com/owner/repo/releases/tag/v0.4.0"), new("https://github.com/owner/repo/releases/download/v0.4.0/release-manifest.json"), new("https://example.com/payload.exe"), package), output));
        Assert.Empty(output.ToArray());
    }
    private sealed class NeverSend : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new InvalidOperationException("Network must not be contacted.");
    }
}
