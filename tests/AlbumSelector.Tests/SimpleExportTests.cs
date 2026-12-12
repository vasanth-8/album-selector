using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using System.IO.Compression;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class SimpleExportTests
{
    [Theory]
    [InlineData("csv")]
    [InlineData("txt")]
    [InlineData("json")]
    [InlineData("xlsx")]
    public async Task SimpleListOmitsMetadataAndCategoryWhenGroupingIsOff(string extension)
    {
        using var folder = new TestFolder(); var photo = folder.Image("Wedding/one.jpg"); photo.SourceName = "private-source"; photo.Tags = "private-tag";
        string output = folder.File("selection." + extension);
        await new ExportService().FilenameListAsync(output, [photo], new(CategoryMode.Flat), includeMetadata: false);
        string text;
        if (extension == "xlsx")
        {
            using var zip = ZipFile.OpenRead(output); text = "";
            foreach (var entry in zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/")))
            { using var reader = new StreamReader(entry.Open()); text += await reader.ReadToEndAsync(); }
        }
        else text = await File.ReadAllTextAsync(output);
        Assert.Contains("one.jpg", text); Assert.DoesNotContain("private-source", text); Assert.DoesNotContain("private-tag", text);
        Assert.DoesNotContain("Rating", text); Assert.DoesNotContain("Category", text); Assert.DoesNotContain("[Selected]", text);
    }

    [AvaloniaFact]
    public async Task FolderCheckboxChangesTheActualDestinationPreview()
    {
        using var folder = new TestFolder(); folder.Image("Wedding/one.jpg");
        var vm = new MainViewModel();
        try
        {
            await vm.OpenProjectAsync(folder.File("export.albumproject")); await vm.AddFolderAsync(folder.Path); vm.All.Single().IsSelected = true;
            var window = new ExportWindow(vm); window.Show(); window.UpdateLayout();
            var controls = window.GetLogicalDescendants().ToArray();
            var checkbox = controls.OfType<CheckBox>().Single(c => c.Name == "OrganiseExportFolders");
            Assert.False(checkbox.IsChecked); Assert.Contains(controls.OfType<TextBlock>(), t => t.Text?.Contains("(destination root)") == true);
            checkbox.IsChecked = true;
            Assert.Contains(controls.OfType<TextBlock>(), t => t.Text?.StartsWith("Wedding   ·") == true);
            window.Close();
        }
        finally { await vm.DisposeAsync(); }
    }
}
