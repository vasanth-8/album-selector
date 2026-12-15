using AlbumSelector.Core;
using AlbumSelector.Services;
using AlbumSelector.ExportUI;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class ExportCategoryTests
{
    [Fact]
    public void MobileStorageIdentityIsNeverPresentedAsAnOriginalFolder()
    {
        var photo = new Photo { SourceId = "mobile-imports", RelativePath = "abcdef123456/photo.jpg", Category = "Candid" };
        Assert.Equal("", CategoryMapper.Map(photo, new(CategoryMode.ParentFolder)));
        Assert.Equal("", CategoryMapper.Map(photo, new(CategoryMode.Hierarchy)));
        Assert.Equal("Candid", CategoryMapper.Map(photo, new(CategoryMode.Manual)));
    }
    [Theory]
    [InlineData("Wedding/Reception/Candid/photo.jpg", "Candid", "Wedding")]
    [InlineData("Wedding/photo.jpg", "Wedding", "Wedding")]
    [InlineData("photo.jpg", "", "")]
    public void ParentAndTopFolderHaveDistinctMeanings(string path, string parent, string top)
    {
        var photo = new Photo { RelativePath = path };
        Assert.Equal(parent, CategoryMapper.Map(photo, new(CategoryMode.ParentFolder)));
        Assert.Equal(top, CategoryMapper.Map(photo, new(CategoryMode.FirstLevel)));
    }
    [AvaloniaTheory]
    [InlineData(340)]
    [InlineData(680)]
    public async Task SharedExportControlsUseParentFolderForActualListAndCopy(int width)
    {
        using var folder = new TestFolder(); var photo = folder.Image("Wedding/Reception/Candid/photo.jpg");
        var control = new ExportGroupingControl("csv"); var window = new Window { Width = width, Height = 720, Content = control };
        window.Show(); window.UpdateLayout();
        try
        {
            Assert.Equal(CategoryMode.Flat, control.Options.Mode);
            control.Organise.IsChecked = true; control.Picker.Options = new(CategoryMode.ParentFolder); window.UpdateLayout();
            Assert.Contains(control.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text?.Contains("→ Candid/photo.jpg") == true);
            Assert.DoesNotContain(ExportCategoryPicker.Common.Concat(ExportCategoryPicker.Other), c => c.Mode is CategoryMode.FirstTwoLevels or CategoryMode.Flat);
            string csv = folder.File("selection.csv"); await new ExportService().FilenameListAsync(csv, [photo], control.Options, includeMetadata: false);
            Assert.Contains("\"Candid\",\"photo.jpg\"", await File.ReadAllTextAsync(csv));
            var plan = await CopyExportPlanner.PlanAsync(folder.File("out"), [photo], control.Options);
            var result = await PlannedCopyExporter.ExecuteAsync(plan.Confirm()); Assert.Equal(1, result.Copied);
            Assert.True(File.Exists(folder.File("out/Candid/photo.jpg")));
            control.Picker.Options = new(CategoryMode.FirstTwoLevels);
            Assert.Equal(CategoryMode.Depth, control.Picker.Options.Mode); Assert.Equal(2, control.Picker.Options.Depth);
            foreach (var choice in ExportCategoryPicker.Common.Concat(ExportCategoryPicker.Other))
            { control.Picker.Options = new(choice.Mode); Assert.Contains(control.Picker.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text?.Contains("Example:") == true); }
            foreach (string type in new[] { "csv", "txt", "xlsx", "json", "pdf", "contact", "zip", "originals" }) Assert.Contains("photo.jpg", ExportTypeHelp.Describe(type));
        }
        finally { window.Close(); }
    }
}
