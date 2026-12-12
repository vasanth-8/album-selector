using AlbumSelector.Core;
using AlbumSelector.Services;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using SkiaSharp;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class TestFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AlbumSelector.Tests", Guid.NewGuid().ToString("N"));
    public TestFolder() => Directory.CreateDirectory(Path);
    public string File(string name) => System.IO.Path.Combine(Path, name);
    public void Dispose() { if (Directory.Exists(Path)) Directory.Delete(Path, true); }
    public Photo Image(string name = "IMG1.jpg", SKColor? colour = null)
    {
        var path = File(name); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        using var bitmap = new SKBitmap(160, 100); using var canvas = new SKCanvas(bitmap); canvas.Clear(colour ?? SKColors.CornflowerBlue);
        using var image = SKImage.FromBitmap(bitmap); using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90); System.IO.File.WriteAllBytes(path, data.ToArray());
        return new Photo { SourceId = "local", SourceName = "Test", RelativePath = name, Path = path, Size = new FileInfo(path).Length, ModifiedUtc = System.IO.File.GetLastWriteTimeUtc(path) };
    }
}

public class IntegrationTests
{
    [Theory]
    [InlineData(1, 160, 100, 255, 0, 0)]
    [InlineData(2, 160, 100, 0, 128, 0)]
    [InlineData(3, 160, 100, 255, 255, 0)]
    [InlineData(4, 160, 100, 0, 0, 255)]
    [InlineData(5, 100, 160, 255, 0, 0)]
    [InlineData(6, 100, 160, 0, 0, 255)]
    [InlineData(7, 100, 160, 255, 255, 0)]
    [InlineData(8, 100, 160, 0, 128, 0)]
    public void ExifOrientationPreservesExpectedCorner(int orientation, int width, int height, byte red, byte green, byte blue)
    {
        using var folder = new TestFolder(); using var raw = new SKBitmap(160, 100); using var canvas = new SKCanvas(raw);
        using var paint = new SKPaint();
        paint.Color = SKColors.Red; canvas.DrawRect(SKRect.Create(0, 0, 80, 50), paint);
        paint.Color = SKColors.Green; canvas.DrawRect(SKRect.Create(80, 0, 80, 50), paint);
        paint.Color = SKColors.Blue; canvas.DrawRect(SKRect.Create(0, 50, 80, 50), paint);
        paint.Color = SKColors.Yellow; canvas.DrawRect(SKRect.Create(80, 50, 80, 50), paint);
        using var image = SKImage.FromBitmap(raw); using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 98); var bytes = jpeg.ToArray();
        byte[] exif = [69, 120, 105, 102, 0, 0, 73, 73, 42, 0, 8, 0, 0, 0, 1, 0, 18, 1, 3, 0, 1, 0, 0, 0, (byte)orientation, 0, 0, 0, 0, 0, 0, 0];
        using (var output = File.Create(folder.File("oriented.jpg")))
        {
            output.Write(bytes.AsSpan(0, 2)); output.Write(new byte[] { 255, 225, 0, 34 }); output.Write(exif); output.Write(bytes.AsSpan(2));
        }
        using var decoded = ImageService.Decode(folder.File("oriented.jpg"), 320);
        Assert.Equal(width, decoded.Width); Assert.Equal(height, decoded.Height);
        var corner = decoded.GetPixel(10, 10);
        Assert.InRange(Math.Abs(corner.Red - red), 0, 20); Assert.InRange(Math.Abs(corner.Green - green), 0, 20); Assert.InRange(Math.Abs(corner.Blue - blue), 0, 20);
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public void CommonCodecsDecode(SKEncodedImageFormat format)
    {
        using var folder = new TestFolder(); using var raw = new SKBitmap(80, 60); using var image = SKImage.FromBitmap(raw); using var encoded = image.Encode(format, 90);
        File.WriteAllBytes(folder.File("image"), encoded.ToArray()); using var decoded = ImageService.Decode(folder.File("image"), 320);
        Assert.Equal(80, decoded.Width); Assert.Equal(60, decoded.Height);
    }
    [Fact]
    public async Task RelocatingSourcePreservesIdentityAndReview()
    {
        using var folder = new TestFolder(); var p = folder.Image("Old/Family/IMG1.jpg");
        p.RelativePath = "Family/IMG1.jpg";
        await using var store = new ProjectStore(folder.File("relocate.albumproject")); await store.InitialiseAsync();
        await store.AddSourceAsync(new("local", "Test", folder.File("Old"))); await store.UpsertPhotosAsync([p]);
        p.IsSelected = true; p.Category = "Wedding"; await store.SaveReviewAsync([p]);
        Directory.Move(folder.File("Old"), folder.File("New")); await store.RelocateSourceAsync("local", folder.File("New"));
        var reopened = Assert.Single(await store.ReadPhotosAsync());
        Assert.Equal(p.Id, reopened.Id); Assert.True(reopened.IsSelected); Assert.Equal("Wedding", reopened.Category);
        Assert.Equal(Path.GetFullPath(folder.File("New/Family/IMG1.jpg")), reopened.Path); Assert.True(File.Exists(reopened.Path));
    }
    [Fact]
    public async Task ProjectReopenAndRescanPreserveSelectionsAndCategories()
    {
        using var folder = new TestFolder(); var p = folder.Image("Family/IMG2.jpg");
        await using (var store = new ProjectStore(folder.File("test.albumproject")))
        {
            await store.InitialiseAsync(); await store.AddSourceAsync(new("local", "Test", folder.Path)); await store.UpsertPhotosAsync([p]);
            p.IsSelected = true; p.IsFavourite = true; p.Rating = 5; p.Category = "Family"; p.Tags = "album"; p.SelectionOrder = 3;
            await store.SaveReviewAsync([p]);
            var replacement = new Photo { SourceId = p.SourceId, Path = p.Path, RelativePath = p.RelativePath, ModifiedUtc = p.ModifiedUtc, Size = p.Size };
            await store.UpsertPhotosAsync([replacement]); await store.BackupAsync(folder.File("backup.albumproject"));
        }
        await using var reopened = new ProjectStore(folder.File("backup.albumproject")); await reopened.InitialiseAsync();
        var restored = Assert.Single(await reopened.ReadPhotosAsync()); Assert.Equal(p.Id, restored.Id); Assert.True(restored.IsSelected);
        Assert.True(restored.IsFavourite); Assert.Equal(5, restored.Rating); Assert.Equal("Family", restored.Category); Assert.Equal("album", restored.Tags); Assert.Equal(3, restored.SelectionOrder);
    }

    [Fact]
    public async Task ScannerFindsNestedImagesAndStableIds()
    {
        using var folder = new TestFolder(); folder.Image("Family/IMG1.jpg"); folder.Image("Family/Couple/IMG2.jpg"); File.WriteAllText(folder.File("ignore.txt"), "not a photo");
        var source = new PhotoSource("s", "Test", folder.Path); var scanner = new LocalPhotoSource(); var first = new List<Photo>();
        await foreach (var p in scanner.ScanAsync(source)) first.Add(p);
        Assert.Equal(2, first.Count); Assert.Contains(first, p => p.RelativePath == "Family/Couple/IMG2.jpg");
        var second = new List<Photo>(); await foreach (var p in scanner.ScanAsync(source)) second.Add(p);
        Assert.Equal(first.Select(p => p.Id), second.Select(p => p.Id));
    }

    [Fact]
    public async Task OriginalExportKeepsBytesTimestampsAndExistingFiles()
    {
        using var folder = new TestFolder(); var photo = folder.Image("Family/IMG1.jpg"); string output = folder.File("Output");
        byte[] before = await File.ReadAllBytesAsync(photo.Path);
        var service = new ExportService(); var first = await service.CopyOriginalsAsync(output, [photo], new()); var second = await service.CopyOriginalsAsync(output, [photo], new(), conflicts: new() { Policy = FilenameConflictPolicy.KeepBoth });
        Assert.Null(first[0].Error); Assert.Null(second[0].Error); Assert.NotEqual(first[0].Destination, second[0].Destination);
        Assert.Equal(before, await File.ReadAllBytesAsync(first[0].Destination)); Assert.Equal(before, await File.ReadAllBytesAsync(photo.Path));
        Assert.Equal(File.GetLastWriteTimeUtc(photo.Path), File.GetLastWriteTimeUtc(first[0].Destination));
        Assert.Empty(Directory.GetFiles(output, "*.partial", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task ExportCannotReplaceOriginal()
    {
        using var folder = new TestFolder(); var p = folder.Image(); var before = await File.ReadAllBytesAsync(p.Path);
        await Assert.ThrowsAsync<IOException>(() => new ExportService().CopyOriginalsAsync(folder.Path, [p], new(CategoryMode.Flat)));
        Assert.Equal(before, await File.ReadAllBytesAsync(p.Path));
        await Assert.ThrowsAsync<IOException>(() => new ExportService().FilenameListAsync(p.Path, [p], new()));
    }

    [Theory]
    [InlineData("csv")]
    [InlineData("txt")]
    [InlineData("json")]
    [InlineData("pdf")]
    [InlineData("xlsx")]
    public async Task ExportsRealFiles(string extension)
    {
        using var folder = new TestFolder(); var p = folder.Image("Family/IMG1.jpg"); var destination = folder.File("selection." + extension);
        await new ExportService().FilenameListAsync(destination, [p], new());
        Assert.True(new FileInfo(destination).Length > 20);
        if (extension == "json") { using var json = JsonDocument.Parse(await File.ReadAllTextAsync(destination)); Assert.Equal(1, json.RootElement.GetProperty("version").GetInt32()); }
        if (extension == "pdf") Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString((await File.ReadAllBytesAsync(destination))[..4]));
        if (extension == "xlsx")
        {
            using var document = SpreadsheetDocument.Open(destination, false);
            Assert.Equal(2, document.WorkbookPart!.Workbook.Sheets!.Count());
            Assert.Empty(new OpenXmlValidator().Validate(document));
        }
        await Assert.ThrowsAsync<IOException>(() => new ExportService().FilenameListAsync(destination, [p], new()));
    }

    [Fact]
    public async Task ExcelUsesUniqueValidWorksheetNamesAndLiteralText()
    {
        using var folder = new TestFolder(); var a = folder.Image("=formula.jpg"); var b = folder.Image("second.jpg");
        a.Category = "Summary"; b.Category = "summary";
        var file = folder.File("test.xlsx"); await new ExportService().FilenameListAsync(file, [a, b], new(CategoryMode.Manual));
        using var doc = SpreadsheetDocument.Open(file, false);
        var sheets = doc.WorkbookPart!.Workbook.Sheets!.Cast<Sheet>().ToArray();
        Assert.Equal(3, sheets.Select(s => s.Name!.Value!).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(doc.WorkbookPart.WorksheetParts.SelectMany(p => p.Worksheet.Descendants<Cell>()), c => Assert.Equal(CellValues.InlineString, c.DataType!.Value));
    }

    [Fact]
    public async Task DuplicateFinderUsesBytesNotFilename()
    {
        using var folder = new TestFolder(); var p = folder.Image("first.jpg"); File.Copy(p.Path, folder.File("renamed.jpg"));
        var second = new Photo { Path = folder.File("renamed.jpg"), RelativePath = "renamed.jpg", Size = p.Size, ModifiedUtc = File.GetLastWriteTimeUtc(folder.File("renamed.jpg")) };
        var groups = await new DuplicateFinder().FindAsync([p, second]); Assert.Equal(2, Assert.Single(groups).Photos.Count);
    }

    [Fact]
    public async Task ThumbnailCacheInvalidatesAndBoundsSize()
    {
        using var folder = new TestFolder(); var p = folder.Image(); var service = new ImageService(folder.File("Cache"));
        var first = await service.ThumbnailAsync(p, 80); using var decoded = SKBitmap.Decode(first); Assert.True(Math.Max(decoded.Width, decoded.Height) <= 80);
        var second = await service.ThumbnailAsync(p, 80); Assert.Equal(first, second);
        p.ModifiedUtc = p.ModifiedUtc.AddMinutes(1); await service.ThumbnailAsync(p, 80); Assert.Equal(2, Directory.GetFiles(folder.File("Cache"), "*.jpg").Length);
        service.TrimDiskCache(0); Assert.Empty(Directory.GetFiles(folder.File("Cache")));
    }

    [Fact]
    public void InvalidImageFailsGracefully()
    {
        using var folder = new TestFolder(); File.WriteAllText(folder.File("bad.jpg"), "invalid");
        Assert.Throws<NotSupportedException>(() => ImageService.Decode(folder.File("bad.jpg"), 320));
    }

    [Fact]
    public async Task CancellationDoesNotLeavePartials()
    {
        using var folder = new TestFolder(); var p = folder.Image(); using var cts = new CancellationTokenSource(); cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ExportService().CopyOriginalsAsync(folder.File("Output"), [p], new(), ct: cts.Token));
        Assert.Empty(Directory.GetFiles(folder.Path, "*.partial", SearchOption.AllDirectories));
    }
}
