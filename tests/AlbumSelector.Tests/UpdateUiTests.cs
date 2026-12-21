using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.ExportUI;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class UpdateUiTests
{
    private static string Root
    {
        get { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "global.json"))) d = d.Parent; return d!.FullName; }
    }
    private static void Capture(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("ALBUMSELECTOR_CAPTURE_DOCS") != "1") return;
        window.UpdateLayout(); string directory = Path.Combine(Root, "artifacts", "product-screenshots"); Directory.CreateDirectory(directory);
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)window.Bounds.Width, (int)window.Bounds.Height), new Vector(96, 96));
        bitmap.Render(window); bitmap.Save(Path.Combine(directory, name + ".png"));
    }
    [AvaloniaFact]
    public async Task UpdatesViewChecksInsideAppAndExplainsOfflineFailuresWithoutBreakingTheWindow()
    {
        string preferences = Path.Combine(AppPaths.Data, "updates.json"); byte[]? prior = File.Exists(preferences) ? File.ReadAllBytes(preferences) : null;
        var window = new Window { Width = 620, Height = 700 };
        using var client = new HttpClient(new Offline());
        var panel = new UpdatesView(window, 560, client); window.Content = new ScrollViewer { Content = panel };
        try
        {
            window.Show(); window.UpdateLayout();
            T Control<T>(string name) where T : Control => panel.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
            Assert.Equal("vasanth-8/album-selector", Control<TextBox>("UpdateRepository").Text);
            await panel.CheckAsync();
            Assert.Contains("Could not check for updates", Control<TextBlock>("UpdateStatus").Text);
            Assert.True(Control<Button>("CheckForUpdates").IsEnabled);
            Assert.False(Control<Button>("InstallUpdate").IsVisible);
            Assert.False(Control<Button>("DownloadUpdate").IsVisible);
            Capture(window, "updates");
        }
        finally { window.Close(); if (prior is null) File.Delete(preferences); else File.WriteAllBytes(preferences, prior); }
    }
    [AvaloniaFact]
    public async Task UpdateButtonsFindPublishedPackageAndDownloadVerifiedBytesBeforeInstallation()
    {
        string preferences = Path.Combine(AppPaths.Data, "updates.json"); byte[]? prior = File.Exists(preferences) ? File.ReadAllBytes(preferences) : null;
        new UpdatePreferences { Repository = "owner/repo" }.Save();
        var target = UpdatePreferences.Target(); const string root = "https://github.com/owner/repo/releases/";
        string filename = "update-fixture-" + Guid.NewGuid().ToString("N") + "." + target.Type;
        byte[] bytes = [1, 2, 3, 4];
        var package = new ReleasePackage(target.Platform, target.Architecture, target.Type, filename, bytes.Length,
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)), "test", "unsigned", "built");
        using var client = new HttpClient(new Published(request => request.RequestUri!.Host == "api.github.com"
            ? System.Net.Http.Json.JsonContent.Create(new[] { new { tag_name = "v99.0.0", html_url = root + "tag/v99.0.0", draft = false, prerelease = false,
                assets = new[] { new { name = "release-manifest.json", browser_download_url = root + "download/v99.0.0/release-manifest.json" },
                    new { name = filename, browser_download_url = root + "download/v99.0.0/" + filename } } } })
            : request.RequestUri.AbsolutePath.EndsWith("release-manifest.json", StringComparison.Ordinal)
                ? System.Net.Http.Json.JsonContent.Create(new ReleaseManifest("99.0.0", "stable", [package])) : new ByteArrayContent(bytes)));
        var window = new Window { Width = 620, Height = 700 };
        var panel = new UpdatesView(window, 560, client); window.Content = panel;
        try
        {
            window.Show(); window.UpdateLayout();
            T Find<T>(string name) where T : Control => panel.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
            Find<Button>("CheckForUpdates").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (int i = 0; i < 200 && !Find<TextBlock>("UpdateStatus").Text!.Contains("99.0.0", StringComparison.Ordinal); i++)
                await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Contains("Version 99.0.0 is available", Find<TextBlock>("UpdateStatus").Text);
            Assert.True(Find<Button>("DownloadUpdate").IsVisible); Assert.False(Find<Button>("InstallUpdate").IsVisible);
            if (OperatingSystem.IsWindows())
            {
                Find<Button>("DownloadUpdate").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 200 && !Find<TextBlock>("UpdateStatus").Text!.Contains("Download verified", StringComparison.Ordinal); i++)
                    await Task.Delay(10, TestContext.Current.CancellationToken);
                Assert.Contains("Download verified", Find<TextBlock>("UpdateStatus").Text);
                Assert.True(Find<Button>("InstallUpdate").IsVisible); Assert.True(Find<Button>("CheckForUpdates").IsEnabled);
                var path = Assert.Single(Directory.GetFiles(Path.Combine(Path.GetTempPath(), "AlbumSelector", "Updates"), filename, SearchOption.AllDirectories));
                Assert.Equal(bytes, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
                // Never launch this fixture or replace an installed application.
            }
        }
        finally
        {
            window.Close(); if (prior is null) File.Delete(preferences); else File.WriteAllBytes(preferences, prior);
            string downloads = Path.Combine(Path.GetTempPath(), "AlbumSelector", "Updates");
            if (Directory.Exists(downloads)) foreach (string path in Directory.GetFiles(downloads, filename, SearchOption.AllDirectories))
            { File.Delete(path); string parent = Path.GetDirectoryName(path)!; if (!Directory.EnumerateFileSystemEntries(parent).Any()) Directory.Delete(parent); }
        }
    }

    private sealed class Published(Func<HttpRequestMessage, HttpContent> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = reply(request) });
    }

    [AvaloniaFact]
    public async Task CurrentProductViewsRenderWithRealAnalysisAndLicensedPhotographs()
    {
        // Also produces reproducible documentation images when explicitly requested.
        using var folder = new TestFolder(); string photos = folder.File("Photographs"); Directory.CreateDirectory(photos);
        foreach (var name in new[] { "chelsea.png", "coffee.png", "astronaut.png" }) File.Copy(Path.Combine(Root, "tests", "AlbumSelector.Tests", "Fixtures", name), Path.Combine(photos, name));
        File.Copy(Path.Combine(photos, "chelsea.png"), Path.Combine(photos, "chelsea-copy.png"));
        var window = new MainWindow { Width = 1440, Height = 900 }; var vm = window.ViewModel;
        try
        {
            await vm.OpenProjectAsync(folder.File("Sample album.albumproject")); await vm.AddFolderAsync(photos);
            var kept = vm.All.Single(p => p.Name == "chelsea.png"); vm.Bulk([kept], p => { p.IsSelected = true; p.IsFavourite = true; p.Category = "Animals"; p.Tags = "Family, Favourites"; p.Rating = 4; }); vm.Current = kept;
            var analysis = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync(vm.All, new() { Mode = AnalysisMode.ObjectAndScene, Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
            window.DisplayAnalysisResults(analysis); window.Show(); window.UpdateLayout();
            for (int i = 0; i < 60; i++) { await Task.Delay(20, TestContext.Current.CancellationToken); window.UpdateLayout(); if (window.GetVisualDescendants().OfType<Image>().Count(image => image.Source is not null) >= 4) break; }
            Assert.Single(ThumbnailStatus.Calculate(vm.All).BestChoices); Assert.True(kept.IsSelected);
            Capture(window, "gallery");
            var viewer = new ViewerWindow(vm) { Width = 1100, Height = 760 }; viewer.Show(); viewer.UpdateLayout(); await Task.Delay(200, TestContext.Current.CancellationToken); Capture(viewer, "preview"); viewer.Close();
            var export = new ExportWindow(vm); export.Show(); export.UpdateLayout(); Capture(export, "export"); export.Close();
            var settings = new BestShotSettingsWindow(new()); settings.Show(); settings.UpdateLayout(); Capture(settings, "analysis"); settings.Close();
        }
        finally
        {
            var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult();
            if (window.IsVisible) { window.Close(); await closed.Task.WaitAsync(TimeSpan.FromSeconds(10)); } else await vm.DisposeAsync();
        }
    }
    private sealed class Offline : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new HttpRequestException("Network is offline.");
    }
}
