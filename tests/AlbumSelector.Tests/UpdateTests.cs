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
    [Fact]
    public async Task InstalledOldVersionFindsStableOnePointZeroAndDownloadsVerifiedInstaller()
    {
        using var folder = new TestFolder(); byte[] bytes = [1, 2, 3, 4];
        using var client = Client(bytes);
        var service = new ReleaseUpdateService(client, "owner/repo");
        var update = Assert.IsType<AvailableUpdate>(await service.CheckAsync("0.4.35", "Windows", "x64", "exe", ct: TestContext.Current.CancellationToken));
        Assert.Equal("1.0.0", update.Version);
        string path = await service.DownloadFileAsync(update, folder.Path, TestContext.Current.CancellationToken);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        await ReleaseUpdateService.VerifyFileAsync(path, update.Metadata, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(path, [9, 9, 9, 9], TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidDataException>(() => ReleaseUpdateService.VerifyFileAsync(path, update.Metadata, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(folder.Path, "*.partial"));
        Assert.Null(await service.CheckAsync("1.0.0", "Windows", "x64", "exe", ct: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(true, false, "stable")]
    [InlineData(false, true, "stable")]
    [InlineData(false, false, "development")]
    public async Task DefaultFeedExcludesDraftsPrereleasesAndDevelopmentChannels(bool draft, bool prerelease, string channel)
    {
        using var client = Client([1, 2], draft: draft, prerelease: prerelease, channel: channel);
        Assert.Null(await new ReleaseUpdateService(client, "owner/repo").CheckAsync("0.4.35", "Windows", "x64", "exe", ct: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("../payload.exe")]
    [InlineData("folder/payload.exe")]
    [InlineData("folder\\payload.exe")]
    public async Task ManifestCannotChooseDestinationPaths(string filename)
    {
        using var client = Client([1], filename: filename);
        Assert.Null(await new ReleaseUpdateService(client, "owner/repo").CheckAsync("0.4.35", "Windows", "x64", "exe", ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CorruptDownloadNeverBecomesAnInstallerAndDoesNotReplaceExistingFiles()
    {
        using var folder = new TestFolder();
        using var client = Client([9, 9], declaredBytes: [1, 2]);
        var service = new ReleaseUpdateService(client, "owner/repo");
        var update = (await service.CheckAsync("0.4.35", "Windows", "x64", "exe", ct: TestContext.Current.CancellationToken))!;
        await Assert.ThrowsAsync<InvalidDataException>(() => service.DownloadFileAsync(update, folder.Path, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(folder.Path));
        using var valid = Client([1, 2]); var validService = new ReleaseUpdateService(valid, "owner/repo");
        update = (await validService.CheckAsync("0.4.35", "Windows", "x64", "exe", ct: TestContext.Current.CancellationToken))!;
        File.WriteAllText(folder.File(update.Metadata.Filename), "previous download");
        await Assert.ThrowsAsync<IOException>(() => validService.DownloadFileAsync(update, folder.Path, TestContext.Current.CancellationToken));
        Assert.Equal("previous download", File.ReadAllText(folder.File(update.Metadata.Filename)));
        Assert.Empty(Directory.GetFiles(folder.Path, "*.partial"));
    }

    [Fact]
    public async Task NewestVersionWinsRatherThanGithubListOrder()
    {
        using var client = Client([1], includeOlderFirst: true);
        Assert.Equal("1.0.0", (await new ReleaseUpdateService(client, "owner/repo").CheckAsync("0.4.0", "Windows", "x64", "exe", ct: TestContext.Current.CancellationToken))!.Version);
    }

    [Fact]
    public void UpdateSettingsPersistAndUseTheDistributedRepository()
    {
        using var folder = new TestFolder(); var settings = UpdatePreferences.Load(folder.Path);
        Assert.Equal("vasanth-8/album-selector", settings.Repository); Assert.True(settings.CheckOnStartup);
        Assert.Equal(UpdatePreferences.CurrentVersion.Contains('-'), settings.IncludePrereleases);
        settings.CheckOnStartup = false; settings.IncludePrereleases = true; settings.Save(folder.Path);
        var restored = UpdatePreferences.Load(folder.Path); Assert.False(restored.CheckOnStartup); Assert.True(restored.IncludePrereleases);
        restored.IncludePrereleases = false; restored.Save(folder.Path);
        Assert.False(UpdatePreferences.Load(folder.Path).IncludePrereleases);
    }

    [Fact]
    public async Task InstalledBetaOneFindsBetaTwoOnlyWithPrereleasesEnabled()
    {
        using var folder = new TestFolder(); byte[] bytes = [4, 3, 2, 1];
        using var client = Client(bytes, prerelease: true, channel: "beta", version: "1.0.0-beta.2");
        var service = new ReleaseUpdateService(client, "owner/repo");
        Assert.Null(await service.CheckAsync("1.0.0-beta.1", "Windows", "x64", "exe", ct: TestContext.Current.CancellationToken));
        var update = Assert.IsType<AvailableUpdate>(await service.CheckAsync("1.0.0-beta.1", "Windows", "x64", "exe", true, TestContext.Current.CancellationToken));
        Assert.Equal("1.0.0-beta.2", update.Version);
        var downloaded = await service.DownloadFileAsync(update, folder.Path, TestContext.Current.CancellationToken);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(downloaded, TestContext.Current.CancellationToken));
        Assert.Null(await service.CheckAsync("1.0.0-beta.2", "Windows", "x64", "exe", true, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartupOptOutDoesNotSendRequests()
    {
        using var folder = new TestFolder(); new UpdatePreferences { CheckOnStartup = false }.Save(folder.Path);
        using var client = new HttpClient(new NeverSend());
        Assert.Null(await UpdatePreferences.CheckAtStartupAsync(client, folder.Path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartupCheckerUsesSavedChannelAndOffersTheCompatiblePackage()
    {
        using var folder = new TestFolder();
        var preferences = new UpdatePreferences { Repository = "owner/repo", IncludePrereleases = false };
        preferences.Save(folder.Path); var target = UpdatePreferences.Target();
        using var client = Client([1, 2], prerelease: true, channel: "beta", version: "99.0.0-beta.3",
            platform: target.Platform, architecture: target.Architecture, packageType: target.Type);
        Assert.Null(await UpdatePreferences.CheckAtStartupAsync(client, folder.Path, TestContext.Current.CancellationToken));
        preferences.IncludePrereleases = true; preferences.Save(folder.Path);
        var update = Assert.IsType<AvailableUpdate>(await UpdatePreferences.CheckAtStartupAsync(client, folder.Path, TestContext.Current.CancellationToken));
        Assert.Equal("99.0.0-beta.3", update.Version); Assert.Equal(target.Platform, update.Metadata.Platform);
    }

    private static HttpClient Client(byte[] bytes, byte[]? declaredBytes = null, bool draft = false, bool prerelease = false,
        string channel = "stable", string? filename = null, bool includeOlderFirst = false, string version = "1.0.0",
        string platform = "Windows", string architecture = "x64", string packageType = "exe")
    {
        const string root = "https://github.com/owner/repo/releases/";
        filename ??= $"AlbumSelector-{platform}-{architecture}-v{version}-Setup.{packageType}";
        var package = new ReleasePackage(platform, architecture, packageType, filename, (declaredBytes ?? bytes).Length,
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(declaredBytes ?? bytes)), "Windows 10", "unsigned", "built");
        object Release(string version) => new
        {
            tag_name = "v" + version,
            html_url = root + "tag/v" + version,
            draft,
            prerelease,
            assets = new[] { new { name = "release-manifest.json", browser_download_url = root + "download/v" + version + "/release-manifest.json" },
                new { name = filename, browser_download_url = root + "download/v" + version + "/" + Uri.EscapeDataString(filename) } }
        };
        return new HttpClient(new Replies(request =>
        {
            string url = request.RequestUri!.ToString();
            if (url.Contains("api.github.com")) return System.Net.Http.Json.JsonContent.Create(includeOlderFirst ? new[] { Release("0.5.0"), Release(version) } : new[] { Release(version) });
            if (url.EndsWith("release-manifest.json")) return System.Net.Http.Json.JsonContent.Create(new ReleaseManifest(url.Contains("v0.5.0") ? "0.5.0" : version, channel, [package]));
            return new ByteArrayContent(bytes);
        }));
    }
    private sealed class Replies(Func<HttpRequestMessage, HttpContent> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = reply(request) });
    }

    private sealed class NeverSend : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new InvalidOperationException("Network must not be contacted.");
    }
}
