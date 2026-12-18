using AlbumSelector.Core;
using AlbumSelector.Services;
using AlbumSelector.Mobile;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class MobileTests
{
    [Fact]
    public async Task ContentUriImportsBytesWithoutTreatingUriAsPath()
    {
        string directory = Path.Combine(Path.GetTempPath(), "AlbumSelector-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            byte[] bytes = [1, 2, 3, 4, 5];
            var importer = new StreamPhotoImporter(directory, 1024);
            var reference = new PhotoReference(PhotoReferenceKind.ContentUri, "content://documents/42", "../../cat.jpg", bytes.Length);
            var p = await importer.ImportAsync(reference, _ => Task.FromResult<Stream>(new MemoryStream(bytes)));
            Assert.Equal(bytes, await File.ReadAllBytesAsync(p.Path)); Assert.Equal("cat.jpg", p.Name);
            Assert.StartsWith(directory + Path.DirectorySeparatorChar, p.Path);
            var again = await importer.ImportAsync(reference, _ => Task.FromResult<Stream>(new MemoryStream(bytes)));
            Assert.Equal(p.Id, again.Id); Assert.Equal(p.Path, again.Path);
            var changedGrant = await importer.ImportAsync(reference with { Identity = "content://new-grant/99", DisplayName = "renamed.jpg" }, _ => Task.FromResult<Stream>(new MemoryStream(bytes)));
            Assert.Equal(p.Id, changedGrant.Id); Assert.Equal(p.ModifiedUtc, changedGrant.ModifiedUtc);
        }
        finally { Directory.Delete(directory, true); }
    }
    [Fact]
    public async Task RevokedGrantFailsWithoutPartialOriginal()
    {
        string directory = Path.Combine(Path.GetTempPath(), "AlbumSelector-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new StreamPhotoImporter(directory).ImportAsync(
                new(PhotoReferenceKind.ContentUri, "content://revoked/1", "photo.jpg"), _ => throw new UnauthorizedAccessException()));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
    [Fact]
    public async Task OversizedUnknownLengthStreamIsBoundedAndCleansPartialFile()
    {
        string directory = Path.Combine(Path.GetTempPath(), "AlbumSelector-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            await Assert.ThrowsAsync<IOException>(() => new StreamPhotoImporter(directory, 32).ImportAsync(
                new(PhotoReferenceKind.PhotoLibrary, "asset:42", "photo.png"), _ => Task.FromResult<Stream>(new MemoryStream(new byte[100]))));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally { Directory.Delete(directory, true); }
    }
    [Fact]
    public async Task SnapshotRoundtripPreservesReviewsAndExcludesSecretsAndPaths()
    {
        var photo = new Photo
        {
            Id = "stable",
            Path = "C:/private/secret.jpg",
            DriveId = "private-cloud",
            AnalysisJson = "face-analysis",
            IsSelected = true,
            Rating = 5,
            Category = "Wedding",
            BestShotOverride = true
        };
        using var stream = new MemoryStream(); await ReviewSnapshotService.WriteAsync(stream, [photo]);
        string json = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        Assert.DoesNotContain("secret.jpg", json); Assert.DoesNotContain("private-cloud", json); Assert.DoesNotContain("face-analysis", json);
        stream.Position = 0; var snapshot = await ReviewSnapshotService.ReadAsync(stream);
        var restored = new Photo { Id = "stable" }; var unrelated = new Photo { Id = "unique", IsSelected = true };
        Assert.Equal(1, ReviewSnapshotService.Apply(snapshot, [restored, unrelated], false));
        Assert.True(restored.IsSelected); Assert.True(restored.BestShotOverride); Assert.Equal(5, restored.Rating); Assert.True(unrelated.IsSelected);
        restored.Category = "Keep local";
        Assert.Equal(0, ReviewSnapshotService.Apply(snapshot, [restored], false)); Assert.Equal("Keep Local", restored.Category);
        Assert.Equal(1, ReviewSnapshotService.Apply(snapshot, [restored], true)); Assert.Equal("Wedding", restored.Category);
    }
    [Theory]
    [InlineData(false, 5, false, false, false)]
    [InlineData(true, 5, false, false, true)]
    [InlineData(true, 80, true, false, false)]
    [InlineData(true, 80, false, true, false)]
    [InlineData(false, 80, false, false, true)]
    public void ResourcePolicyPausesForBatteryThermalsAndMemory(bool charging, int battery, bool hot, bool lowMemory, bool expected)
    {
        Assert.Equal(expected, new ProcessingPolicy().CanProcess(new(charging, battery, hot, lowMemory)));
    }
    [Fact]
    public async Task MalformedSnapshotCannotIntroduceNullReviewFields()
    {
        foreach (string json in new[] { "{\"Schema\":1,\"Reviews\":[null]}", "{\"Schema\":1,\"Reviews\":[{\"Id\":\"photo\",\"Category\":null,\"Tags\":\"\",\"Colour\":\"\"}]}" })
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
            await Assert.ThrowsAsync<InvalidDataException>(() => ReviewSnapshotService.ReadAsync(stream));
        }
    }
    [AvaloniaFact]
    public async Task MobileLayoutsRenderRealXamlInBothThemes()
    {
        string directory = Path.Combine(Path.GetTempPath(), "AlbumSelector-mobile-ui-" + Guid.NewGuid().ToString("N"));
        await using var vm = new MobileWorkspace(directory); await vm.InitializeAsync();
        var view = new MobileView { DataContext = vm }; var window = new Window { Content = view, Width = 420, Height = 850 };
        window.Show(); window.UpdateLayout();
        Assert.Single(view.FindControl<Grid>("ContentGrid")!.ColumnDefinitions);
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            window.RequestedThemeVariant = theme; window.UpdateLayout();
            using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(420, 850), new Vector(96, 96));
            bitmap.Render(window); bitmap.Save(Path.Combine(root!.FullName, "artifacts", "MOBILE-" + theme + ".png"));
        }
        window.Width = 1100; window.Height = 800;
        await Task.Delay(150, TestContext.Current.CancellationToken); window.UpdateLayout();
        Assert.Equal(2, view.FindControl<Grid>("ContentGrid")!.ColumnDefinitions.Count);
        using (var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1100, 800), new Vector(96, 96)))
        { bitmap.Render(window); bitmap.Save(Path.Combine(root!.FullName, "artifacts", "MOBILE-Tablet.png")); }
        window.Close();
    }
    [AvaloniaFact]
    public async Task MobileWorkspaceRestoresReviewsAndRunsBundledLocalModels()
    {
        string directory = Path.Combine(Path.GetTempPath(), "AlbumSelector-mobile-analysis-" + Guid.NewGuid().ToString("N"));
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        string fixture = Path.Combine(root!.FullName, "tests", "AlbumSelector.Tests", "Fixtures", "chelsea.png");
        string id;
        await using (var vm = new MobileWorkspace(directory))
        {
            await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://fixture/chelsea", "cat.png"),
                _ => Task.FromResult<Stream>(File.OpenRead(fixture)), TestContext.Current.CancellationToken);
            var photo = Assert.Single(vm.Photos); id = photo.Id;
            photo.IsSelected = true; photo.Category = "Pets"; await vm.SaveAsync();
            await vm.AnalyseAsync(); Assert.NotNull(photo.Quality); Assert.InRange(photo.Quality.Value, 0, 100);
            Assert.True(photo.IsSelected); Assert.False(photo.IsRejected); Assert.Equal(AnalysisMode.Automatic, vm.Mode);
            // Verify committed state while the workspace is still running; Dispose must not hide missing saves.
            await using var concurrent = new ProjectStore(Path.Combine(directory, "Mobile.albumproject"));
            await concurrent.InitialiseAsync();
            var committed = Assert.Single(await concurrent.ReadPhotosAsync()); Assert.NotNull(committed.Quality); Assert.True(committed.IsSelected);
            vm.Mode = AnalysisMode.ObjectAndScene; vm.AnalysisOptions.Weights[QualityMetric.Sharpness] = 27; vm.SavePreferences();
        }
        await using (var restored = new MobileWorkspace(directory))
        {
            await restored.InitializeAsync(); var photo = Assert.Single(restored.Photos);
            Assert.Equal(id, photo.Id); Assert.Equal("Pets", photo.Category); Assert.True(photo.IsSelected); Assert.NotNull(photo.Quality);
            Assert.Equal(AnalysisMode.ObjectAndScene, restored.Mode); Assert.Equal(27, restored.AnalysisOptions.Weights[QualityMetric.Sharpness]);
        }
        Directory.Delete(directory, true);
    }
    [Fact]
    public async Task ZipExportPreservesBytesAndSeparatesDuplicateNamesSafely()
    {
        byte[] bytes = [10, 20, 30, 40]; string path = Path.GetTempFileName();
        try
        {
            await File.WriteAllBytesAsync(path, bytes);
            var photos = new[] { new Photo { Path = path, RelativePath = "cat.jpg", Category = "../../Pets", Size = 4 },
                new Photo { Path = path, RelativePath = "cat.jpg", Category = "../../Pets", Size = 4 } };
            using var output = new MemoryStream(); await OriginalZipExporter.ExportAsync(output, photos, new LocalPhotoSource(), new(CategoryMode.Manual), conflicts: new() { Policy = FilenameConflictPolicy.KeepBoth });
            output.Position = 0; using var zip = new System.IO.Compression.ZipArchive(output);
            var originals = zip.Entries.Where(e => e.FullName.StartsWith("Photos/")).ToArray();
            Assert.Equal(2, originals.Length); Assert.NotEqual(originals[0].FullName, originals[1].FullName);
            foreach (var entry in originals) { Assert.DoesNotContain("../", entry.FullName); using var data = new MemoryStream(); using var input = entry.Open(); await input.CopyToAsync(data); Assert.Equal(bytes, data.ToArray()); }
            Assert.NotNull(zip.GetEntry("Export-summary.json"));
        }
        finally { File.Delete(path); }
    }
    [AvaloniaFact]
    public async Task MobileGroupsSimilarNonHumanImportsAcrossPrivateIdentityFolders()
    {
        string directory = Path.Combine(Path.GetTempPath(), "AlbumSelector-mobile-group-" + Guid.NewGuid().ToString("N"));
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        string fixture = Path.Combine(root!.FullName, "tests", "AlbumSelector.Tests", "Fixtures", "chelsea.png");
        using var image = SkiaSharp.SKImage.FromEncodedData(fixture);
        using var encoded = image.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 95); byte[] jpeg = encoded.ToArray();
        await using (var vm = new MobileWorkspace(directory))
        {
            await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://a", "cat.png"), _ => Task.FromResult<Stream>(File.OpenRead(fixture)), TestContext.Current.CancellationToken);
            await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://b", "cat-near.jpg"), _ => Task.FromResult<Stream>(new MemoryStream(jpeg)), TestContext.Current.CancellationToken);
            Assert.Equal(2, vm.Photos.Count); Assert.NotEqual(vm.Photos[0].Folder, vm.Photos[1].Folder);
            await vm.AnalyseAsync();
            if (vm.Recommendations.Count == 0)
            {
                using var models = new ContentModels(Path.Combine(root.FullName, "models"), new BestShotOptions { Hardware = InferencePreference.CpuOnly });
                foreach (var p in vm.Photos)
                {
                    using var decoded = ImageService.Decode(p.Path, 640);
                    p.AnalysisReason += " Detections: " + string.Join("; ", models.Detect(decoded).Select(o => $"{o.Label}:{o.Confidence:0.00}:{o.Box}"));
                }
            }
            Assert.True(vm.Recommendations.Count == 1, string.Join("\n", vm.Photos.Select(p => $"{p.Name}: capture={p.CaptureUtc:O}, modified={p.ModifiedUtc:O}, quality={p.Quality}, {p.AnalysisReason}")));
            Assert.NotNull(vm.Photos[0].SimilarGroup); Assert.Equal(vm.Photos[0].SimilarGroup, vm.Photos[1].SimilarGroup);
            Assert.All(vm.Photos, p => Assert.False(p.IsRejected));
        }
        Directory.Delete(directory, true);
    }
    [Fact]
    public async Task PrivateStagingResolvesSandboxAliasWithoutRelaxingUserExportLinkChecks()
    {
        string directory = Path.Combine(Path.GetTempPath(), "AlbumSelector-staging-" + Guid.NewGuid().ToString("N"));
        string physical = Path.Combine(directory, "physical"), alias = Path.Combine(directory, "alias");
        Directory.CreateDirectory(Path.Combine(physical, "cache"));
        try
        {
            try { Directory.CreateSymbolicLink(alias, physical); }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
            { Assert.Skip("This host does not permit creating the sandbox-alias integration fixture."); }
            var photos = new[] { new Photo { RelativePath = "cat.jpg", Path = Path.Combine(directory, "cat.jpg") } };
            var export = new ExportService();
            await Assert.ThrowsAsync<IOException>(() => export.FilenameListAsync(Path.Combine(alias, "cache", "blocked.csv"), photos, new()));
            string safe = Path.Combine(AppPaths.PhysicalDirectory(Path.Combine(alias, "cache")), "safe.csv");
            await export.FilenameListAsync(safe, photos, new()); Assert.Contains("cat.jpg", await File.ReadAllTextAsync(safe));
        }
        finally
        {
            if (Directory.Exists(alias)) Directory.Delete(alias);
            Directory.Delete(directory, true);
        }
    }
}
