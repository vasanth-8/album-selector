using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Mobile;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using System.Text.Json;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class FolderRemovalExportTests
{
    [AvaloniaFact]
    public async Task DesktopRemovalCancelsSafelyAndPersistsWithoutDeletingOriginals()
    {
        using var folder = new TestFolder(); var first = folder.Image("Candid/a.jpg"); var sibling = folder.Image("Candid extra/b.jpg");
        var window = new MainWindow(); var vm = window.ViewModel; string project = folder.File("project.albumproject");
        await vm.OpenProjectAsync(project); await vm.AddFolderAsync(folder.Path); window.Show(); window.UpdateLayout();
        try
        {
            var scope = vm.Folders.Single(f => f.RelativePath == "Candid"); vm.CurrentFolder = scope;
            vm.All[0].IsSelected = true; await vm.FlushAsync();
            var remove = window.FindControl<Button>("RemoveFolderButton")!;
            remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var dialog = window.OwnedWindows.Single(w => w.Title == "Remove folder from project");
            dialog.UpdateLayout(); dialog.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Cancel")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(40, TestContext.Current.CancellationToken); Assert.Equal(2, vm.All.Count);
            vm.CurrentFolder = vm.Folders.Single(f => f.RelativePath == "Candid extra"); window.UpdateLayout();
            var cross = window.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("folderRemove") && ReferenceEquals(b.DataContext, scope));
            Assert.Equal(0, cross.Opacity);
            var point = cross.TranslatePoint(new Point(14, 14), window)!.Value;
            window.MouseMove(point); window.UpdateLayout(); Assert.Equal(1, cross.Opacity);
            cross.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.Same(scope, vm.CurrentFolder);
            dialog = window.OwnedWindows.Single(w => w.Title == "Remove folder from project"); dialog.UpdateLayout();
            dialog.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Cancel")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(40, TestContext.Current.CancellationToken); Assert.Equal(2, vm.All.Count);
            string backup = await vm.RemoveFolderAsync(new(scope.SourceId, scope.RelativePath));
            Assert.Equal("b.jpg", Assert.Single(vm.All).Name); Assert.True(File.Exists(first.Path)); Assert.True(File.Exists(sibling.Path));
            await vm.RefreshSourcesAsync(); Assert.Single(vm.All);
            await vm.OpenProjectAsync(project); await vm.RefreshSourcesAsync(); Assert.Single(vm.All);
            await using var saved = new ProjectStore(backup); await saved.InitialiseAsync(); Assert.Equal(2, (await saved.ReadPhotosAsync()).Count);
            await vm.RemoveFolderAsync(new(vm.Sources.Single().Id, "")); Assert.Empty(vm.All); Assert.Empty(vm.Sources);
            await vm.OpenProjectAsync(project); Assert.Empty(vm.All); Assert.Empty(vm.Sources);
            Assert.True(File.Exists(first.Path)); Assert.True(File.Exists(sibling.Path));
        }
        finally { var done = new TaskCompletionSource(); window.Closed += (_, _) => done.SetResult(); window.Close(); await done.Task; }
    }

    [AvaloniaFact]
    public async Task MobileFolderRemovalSurvivesReimportAndBackupRestoresReviews()
    {
        using var folder = new TestFolder(); var image = folder.Image(); string directory = folder.File("workspace");
        var source = new PhotoSource("folder", "Wedding", "content://folder", "mobile-folder");
        var vm = new MobileWorkspace(directory); string backup;
        try
        {
            async Task Import(string path) => await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, path, "photo.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default, source, path);
            await Import("Candid/photo.jpg"); await Import("Candid extra/photo.jpg");
            await vm.BulkReviewAsync([vm.Photos[0]], p => { p.IsSelected = true; p.Rating = 4; });
            string original = vm.Photos[0].Path;
            backup = await vm.RemoveFolderAsync(new("folder", "Candid")); Assert.Single(vm.Photos); Assert.True(File.Exists(original));
            await Import("Candid/photo.jpg"); Assert.Single(vm.Photos);
            await vm.OpenProjectAsync(backup); Assert.Equal(2, vm.Photos.Count); Assert.Single(vm.Photos, p => p.IsSelected && p.Rating == 4);
            await vm.RemoveFolderAsync(new("folder", "")); Assert.Empty(vm.Photos); Assert.True(File.Exists(original));
            await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://new", "new.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default);
            Assert.Single(vm.Photos);
        }
        finally { await vm.DisposeAsync(); }
        await using var reopened = new MobileWorkspace(directory); await reopened.InitializeAsync(); Assert.Single(reopened.Photos);
    }

    [Theory]
    [InlineData("csv")]
    [InlineData("json")]
    [InlineData("xlsx")]
    public async Task FlatDetailedReportsKeepCategoriesAndRootParentModeUsesImportedFolder(string format)
    {
        using var folder = new TestFolder(); var photo = folder.Image("photo.jpg"); photo.SourceName = "Wedding"; photo.Category = "Album Favourites";
        Assert.Equal("Wedding", CategoryMapper.Map(photo, new(CategoryMode.ParentFolder)));
        string output = folder.File("selection." + format); await new ExportService().FilenameListAsync(output, [photo], new(CategoryMode.Flat), includeMetadata: true);
        if (format == "xlsx")
        {
            using var workbook = SpreadsheetDocument.Open(output, false);
            Assert.Contains(workbook.WorkbookPart!.WorksheetParts.SelectMany(p => p.Worksheet.Descendants<Text>()), cell => cell.Text == "Album Favourites");
            Assert.DoesNotContain(workbook.WorkbookPart.WorksheetParts.SelectMany(p => p.Worksheet.Descendants<Row>()).Skip(1), row => row.Elements<Cell>().FirstOrDefault()?.InnerText == "");
        }
        else if (format == "json") { using var data = JsonDocument.Parse(await File.ReadAllTextAsync(output)); Assert.Equal("Album Favourites", data.RootElement.GetProperty("photos")[0].GetProperty("category").GetString()); }
        else Assert.Contains("\"Album Favourites\",\"photo.jpg\"", await File.ReadAllTextAsync(output));
        photo.Category = ""; Assert.Equal("Wedding", ExportService.ReportCategory(photo, new(CategoryMode.Flat)));
        photo.SourceName = ""; Assert.Equal("Uncategorised", ExportService.ReportCategory(photo, new(CategoryMode.Flat)));
        Assert.Equal("", CategoryMapper.Map(photo, new(CategoryMode.Flat)));
    }
}
