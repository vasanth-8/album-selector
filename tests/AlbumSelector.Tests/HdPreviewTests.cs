using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Mobile;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SkiaSharp;
using System.Net;
using Xunit;

namespace AlbumSelector.Tests;

public class HdPreviewTests
{
    [Fact]
    public void DesktopDefaultsAndMissingPreferenceUseStandardPreviewButExplicitHdChoiceIsRetained()
    {
        Assert.False(new UserPreferences().HdPreview);
        var legacy = System.Text.Json.JsonSerializer.Deserialize<UserPreferences>("{}");
        Assert.False(legacy!.HdPreview);
        var explicitChoice = System.Text.Json.JsonSerializer.Deserialize<UserPreferences>("{\"HdPreview\":true}");
        Assert.True(explicitChoice!.HdPreview);
        Assert.Equal(PreviewQuality.StandardEdge, PreviewQuality.Edge(legacy.HdPreview));
    }

    [AvaloniaFact]
    public async Task MobileDefaultsAndLegacyMissingSettingAreOffButSavedHdChoiceIsRetained()
    {
        using var files = new TestFolder(); string directory = files.File("workspace");
        await using (var fresh = new MobileWorkspace(directory))
        {
            Assert.False(fresh.HdPreview); Assert.Equal(PreviewQuality.StandardEdge, fresh.PreviewEdge);
            await fresh.InitializeAsync(); fresh.HdPreview = true;
        }
        await using (var saved = new MobileWorkspace(directory)) Assert.True(saved.HdPreview);
        string path = Path.Combine(directory, "mobile-settings.json");
        var json = System.Text.Json.Nodes.JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        json.AsObject().Remove("HdPreview"); await File.WriteAllTextAsync(path, json.ToJsonString());
        await using var legacy = new MobileWorkspace(directory); Assert.False(legacy.HdPreview);
    }

    private static Photo LargeImage(TestFolder files)
    {
        var path = files.File("large.jpg");
        using var image = new SKBitmap(4096, 2304); using var canvas = new SKCanvas(image); canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Black, StrokeWidth = 2 };
        for (int x = 0; x < image.Width; x += 10) canvas.DrawLine(x, 0, x, image.Height, paint);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 98); File.WriteAllBytes(path, data.ToArray());
        return new Photo { Path = path, Id = "large", SourceId = "local", RelativePath = "large.jpg", Size = new FileInfo(path).Length, ModifiedUtc = File.GetLastWriteTimeUtc(path) };
    }

    [Fact]
    public async Task LocalHdUsesOriginalPixelsAndNeverReusesStandardCacheOrUpscalesSmallImages()
    {
        using var files = new TestFolder(); var photo = LargeImage(files); var images = new ImageService(files.File("cache"), 1);
        using var standard = SKBitmap.Decode(await images.PreviewAsync(photo, 1280)); Assert.Equal(1280, standard.Width);
        using var hd = SKBitmap.Decode(await images.PreviewAsync(photo, 4096)); Assert.Equal(4096, hd.Width); Assert.Equal(2304, hd.Height);
        Assert.NotEqual(standard.Bytes.Length, hd.Bytes.Length);
        var small = files.Image("small.jpg"); using var native = SKBitmap.Decode(await images.PreviewAsync(small, 4096)); Assert.Equal(160, native.Width);
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => images.PreviewAsync(photo, 4096, cancelled.Token));
    }

    private sealed class Credentials : ICredentialStore
    {
        public Task SaveAsync(string value) => Task.CompletedTask;
        public Task<string?> ReadAsync() => Task.FromResult<string?>(null);
        public Task DeleteAsync() => Task.CompletedTask;
    }
    private sealed class Handler(byte[] image) : HttpMessageHandler
    {
        public int Originals;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Contains("alt=media", request.RequestUri!.Query); Originals++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(image) });
        }
    }
    [Fact]
    public async Task DriveHdDownloadsOriginalAndKeepsResolutionCachesSeparate()
    {
        using var files = new TestFolder(); var original = LargeImage(files); using var handler = new Handler(await File.ReadAllBytesAsync(original.Path)); using var http = new HttpClient(handler);
        var drive = new GoogleDriveService(http, new Credentials()) { PublicApiKey = "key" }; var images = new ImageService(files.File("cache"));
        var photo = new Photo { Id = "remote", SourceId = "public-drive:folder", DriveId = "image", ThumbnailUrl = "https://images.googleusercontent.com/tiny", Size = original.Size };
        using var standard = SKBitmap.Decode(await drive.PreviewAsync(photo, images, default, 1280)); Assert.Equal(1280, standard.Width);
        using var hd = SKBitmap.Decode(await drive.PreviewAsync(photo, images, default, 4096)); Assert.Equal(4096, hd.Width); Assert.Equal(4096, photo.Width); Assert.Equal(2304, photo.Height);
        await drive.PreviewAsync(photo, images, default, 4096); Assert.Equal(2, handler.Originals);
        Assert.True(drive.HasCachedPreview(photo, 1280)); Assert.True(drive.HasCachedPreview(photo, 4096)); drive.ClearPreviewCache();
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++) await Task.Delay(25, TestContext.Current.CancellationToken);
        Assert.True(condition());
    }

    [AvaloniaFact]
    public async Task DesktopSettingReloadsActualViewerAtHigherAndLowerResolution()
    {
        using var files = new TestFolder(); LargeImage(files); var window = new MainWindow(); var vm = window.ViewModel; bool previous = vm.Preferences.HdPreview;
        await vm.OpenProjectAsync(files.File("project.albumproject")); await vm.AddFolderAsync(files.Path); vm.Preferences.HdPreview = false; vm.Current = vm.All[0]; window.Show();
        try
        {
            await WaitFor(() => vm.Preview?.PixelSize.Width == 1280);
            window.FindControl<Button>("SettingsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var settings = window.OwnedWindows.Single(w => w.Title == "Settings"); settings.UpdateLayout();
            var hd = settings.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Name == "HdPreviewSetting"); hd.IsChecked = true;
            await WaitFor(() => vm.Preview?.PixelSize.Width == vm.PreviewEdge); Assert.True(vm.Preview!.PixelSize.Width > 2048);
            var viewer = new ViewerWindow(vm); viewer.Show(window); viewer.UpdateLayout();
            Assert.Same(vm.Preview, viewer.GetVisualDescendants().OfType<AlbumSelector.ExportUI.PhotoViewport>().Single().Source);
            viewer.Close(); hd.IsChecked = false; await WaitFor(() => vm.Preview?.PixelSize.Width == 1280); Assert.False(UserPreferences.Load().HdPreview);
            settings.Close();
        }
        finally
        {
            vm.Preferences.HdPreview = previous; vm.Preferences.Save(); foreach (var child in window.OwnedWindows.ToArray()) child.Close();
            var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.SetResult(); window.Close(); await closed.Task;
        }
    }

    [AvaloniaFact]
    public async Task MobilePreviewSettingPersistsAndChangesLoadedBitmap()
    {
        using var files = new TestFolder(); var original = LargeImage(files); string directory = files.File("workspace");
        await using (var vm = new MobileWorkspace(directory))
        {
            await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://image", "large.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(original.Path)), default);
            vm.HdPreview = false; vm.Current = vm.Photos[0]; await WaitFor(() => vm.Preview?.PixelSize.Width == 1280);
            vm.HdPreview = true; await WaitFor(() => vm.Preview?.PixelSize.Width == vm.PreviewEdge); Assert.True(vm.Preview!.PixelSize.Width > 2048);
            vm.HdPreview = false; await WaitFor(() => vm.Preview?.PixelSize.Width == 1280);
        }
        await using var reopened = new MobileWorkspace(directory); Assert.False(reopened.HdPreview);
    }
}
