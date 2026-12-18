using AlbumSelector.Core;
using AlbumSelector.Services;
using DocumentFormat.OpenXml.Packaging;
using System.Text;
using System.Text.Json;
using Xunit;

namespace AlbumSelector.Tests;

public class ExportReplacementTests
{
    [Fact]
    public async Task SystemTemporaryAliasesRemainUsableWhileSourceAndUserLinkProtectionStayEnabled()
    {
        using var folder = new TestFolder(); var photo = folder.Image("original.jpg");
        byte[] original = await File.ReadAllBytesAsync(photo.Path, TestContext.Current.CancellationToken);
        string physicalSource = ExportService.NormalizeExportPath(photo.Path);
        Assert.Throws<IOException>(() => ExportService.RejectSourceDestination(physicalSource, [photo]));
        string destination = folder.File("copies");
        var results = await new ExportService().CopyOriginalsAsync(destination, [photo], new(AlbumSelector.Core.CategoryMode.Flat), ct: TestContext.Current.CancellationToken);
        Assert.Equal("Copied", Assert.Single(results).Status);
        Assert.Equal(original, await File.ReadAllBytesAsync(Path.Combine(destination, photo.Name), TestContext.Current.CancellationToken));
        Assert.Equal(original, await File.ReadAllBytesAsync(photo.Path, TestContext.Current.CancellationToken));
        if (!OperatingSystem.IsWindows())
        {
            string link = folder.File("user-created-link"); Directory.CreateSymbolicLink(link, destination);
            Assert.Throws<IOException>(() => ExportService.RejectReparseAncestors(Path.Combine(link, "nested")));
        }
    }

    [Theory]
    [InlineData("csv")]
    [InlineData("txt")]
    [InlineData("json")]
    [InlineData("xlsx")]
    [InlineData("pdf")]
    public async Task ConfirmedReplacementWritesRealOutputAndLeavesNoOldTrailingBytes(string format)
    {
        using var folder = new TestFolder(); var photo = folder.Image("Wedding/new.jpg"); var file = folder.File("selection." + format);
        string original = new('z', 2_000_000); await File.WriteAllTextAsync(file, original);
        var exports = new ExportService();
        await Assert.ThrowsAsync<IOException>(() => exports.FilenameListAsync(file, [photo], new()));
        Assert.Equal(original, await File.ReadAllTextAsync(file));
        await exports.FilenameListAsync(file, [photo], new(), overwrite: true);
        Assert.True(new FileInfo(file).Length < original.Length);
        if (format is "csv" or "txt") Assert.Contains("new.jpg", await File.ReadAllTextAsync(file));
        if (format == "json") { using var json = JsonDocument.Parse(await File.ReadAllTextAsync(file)); Assert.Equal("new.jpg", json.RootElement.GetProperty("photos")[0].GetProperty("Name").GetString()); }
        if (format == "xlsx") { using var excel = SpreadsheetDocument.Open(file, false); Assert.NotNull(excel.WorkbookPart); }
        if (format == "pdf") Assert.StartsWith("%PDF", Encoding.ASCII.GetString(await File.ReadAllBytesAsync(file)));
        Assert.Empty(Directory.GetFiles(folder.Path, "*.partial"));
    }

    [Fact]
    public async Task CancellationFailureAndSourceProtectionKeepExistingFiles()
    {
        using var folder = new TestFolder(); var photo = folder.Image(); var exports = new ExportService();
        var file = folder.File("selection.csv"); await File.WriteAllTextAsync(file, "old report");
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => exports.FilenameListAsync(file, [photo], new(), cancellation.Token, overwrite: true));
        Assert.Equal("old report", await File.ReadAllTextAsync(file));
        string unsupported = folder.File("report.unknown"); await File.WriteAllTextAsync(unsupported, "old report");
        await Assert.ThrowsAsync<NotSupportedException>(() => exports.FilenameListAsync(unsupported, [photo], new(), overwrite: true));
        Assert.Equal("old report", await File.ReadAllTextAsync(unsupported));
        var original = await File.ReadAllBytesAsync(photo.Path);
        await Assert.ThrowsAsync<IOException>(() => exports.FilenameListAsync(photo.Path, [photo], new(), overwrite: true));
        await Assert.ThrowsAsync<IOException>(() => exports.ContactSheetAsync(photo.Path, [photo], new(), overwrite: true));
        Assert.Equal(original, await File.ReadAllBytesAsync(photo.Path)); Assert.Empty(Directory.GetFiles(folder.Path, "*.partial"));
    }

    [Fact]
    public async Task ContactSheetReplacesOnlyWhenAuthorized()
    {
        using var folder = new TestFolder(); var photo = folder.Image(); string file = folder.File("contact.pdf"); await File.WriteAllTextAsync(file, "old contact");
        var exports = new ExportService();
        await Assert.ThrowsAsync<IOException>(() => exports.ContactSheetAsync(file, [photo], new()));
        Assert.Equal("old contact", await File.ReadAllTextAsync(file));
        await exports.ContactSheetAsync(file, [photo], new(), overwrite: true);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(await File.ReadAllBytesAsync(file)));
    }

    [Fact]
    public async Task ProviderOutputIsRewoundAndTruncatedForSmallerReplacement()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("new export"));
        using var output = new MemoryStream(); output.Write(new byte[10000]); output.Position = 700;
        await ExportService.ReplaceStreamContentsAsync(input, output);
        Assert.Equal("new export", Encoding.UTF8.GetString(output.ToArray()));
    }
}
