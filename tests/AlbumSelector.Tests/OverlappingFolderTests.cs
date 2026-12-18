using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Mobile;
using AlbumSelector.Services;
using Avalonia.Headless.XUnit;
using Xunit;

namespace AlbumSelector.Tests;

public class OverlappingFolderTests
{
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DesktopOverlappingImportsPreserveIdentityReviewsAndDistinctFiles(bool childFirst)
    {
        using var files = new TestFolder(); files.Image("Parent/Child/same.jpg"); files.Image("Parent/Other/same.jpg");
        var vm = new MainViewModel(); string project = files.File("test.albumproject");
        await vm.OpenProjectAsync(project);
        try
        {
            await vm.AddFolderAsync(files.File(childFirst ? "Parent/Child" : "Parent"));
            var reviewed = vm.All.First(p => p.Path.Contains("Child")); string id = reviewed.Id;
            reviewed.IsSelected = true; reviewed.Rating = 5; reviewed.Tags = "keep review"; await vm.FlushAsync();
            await vm.AddFolderAsync(files.File(childFirst ? "Parent" : "Parent/Child"));
            Assert.Equal(2, vm.All.Count); Assert.Single(vm.Sources);
            Assert.Contains(vm.All, p => p.Id == id && p.IsSelected && p.Rating == 5 && p.Tags == "Keep Review" && p.RelativePath == "Child/same.jpg");
            await vm.RefreshSourcesAsync(); Assert.Equal(2, vm.All.Count);
            await vm.OpenProjectAsync(project); Assert.Equal(2, vm.All.Count);
            Assert.Contains(vm.All, p => p.Id == id && p.IsSelected && p.Rating == 5);
            await vm.RemoveFolderAsync(new(vm.Sources.Single().Id, "Child"));
            await vm.AddFolderAsync(files.File("Parent/Child")); Assert.Single(vm.All);
        }
        finally { await vm.FlushAsync(); await vm.DisposeAsync(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MobileDocumentTreeOverlapPreservesReviewsAndDistinctSameContentFiles(bool childFirst)
    {
        using var files = new TestFolder(); var image = files.Image(); string directory = files.File("workspace");
        var parent = new PhotoSource("parent", "Wedding", "content://com.android.externalstorage.documents/tree/primary%3ADownload%2FWedding", "mobile-folder");
        var child = new PhotoSource("child", "Candid", "content://com.android.externalstorage.documents/tree/primary%3ADownload%2FWedding%2FCandid/document/primary%3ADownload%2FWedding%2FCandid", "mobile-folder");
        await using var vm = new MobileWorkspace(directory);
        async Task Import(PhotoSource source, string relative) => await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, source.Location + relative, "same.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default, source, relative);
        await Import(childFirst ? child : parent, childFirst ? "same.jpg" : "Candid/same.jpg");
        var reviewed = Assert.Single(vm.Photos); string id = reviewed.Id;
        await vm.BulkReviewAsync([reviewed], p => { p.IsSelected = true; p.Rating = 4; p.Tags = "retained"; });
        await Import(childFirst ? parent : child, childFirst ? "Candid/same.jpg" : "same.jpg");
        await Import(parent, "Other/same.jpg"); Assert.Equal(2, vm.Photos.Count);
        Assert.Contains(vm.Photos, p => p.Id == id && p.IsSelected && p.Rating == 4 && p.Tags == "Retained" && p.SourceId == parent.Id && p.RelativePath == "Candid/same.jpg");
        await vm.SaveAsync();
        await using var saved = new ProjectStore(Path.Combine(directory, "Mobile.albumproject")); await saved.InitialiseAsync();
        Assert.Equal(2, (await saved.ReadPhotosAsync()).Count); Assert.DoesNotContain(await saved.ReadSourcesAsync(), s => s.Id == child.Id);
    }

    [Fact]
    public void FolderAncestryRespectsBoundariesAndProviderIdentity()
    {
        var parent = new PhotoSource("a", "Photo", "content://provider/tree/primary%3APhoto", "mobile-folder");
        Assert.False(SourceFolderOverlap.TryRelative(parent, parent with { Location = "content://provider/tree/primary%3APhotosExtra" }, out _));
        Assert.False(SourceFolderOverlap.TryRelative(parent, parent with { Location = "content://other/tree/primary%3APhoto%2FChild" }, out _));
        Assert.True(SourceFolderOverlap.TryRelative(parent, parent with { Location = "content://provider/tree/primary%3APhoto%2FChild" }, out string relative)); Assert.Equal("Child", relative);
    }

    [AvaloniaFact]
    public async Task RemovedDescendantsRemainExcludedWhenParentIsAdded()
    {
        using var files = new TestFolder(); files.Image("Parent/Child/Excluded/a.jpg"); files.Image("Parent/Child/b.jpg"); files.Image("Parent/c.jpg");
        await using var vm = new MainViewModel(); await vm.OpenProjectAsync(files.File("test.albumproject"));
        await vm.AddFolderAsync(files.File("Parent/Child"));
        await vm.RemoveFolderAsync(new(vm.Sources.Single().Id, "Excluded"));
        await vm.AddFolderAsync(files.File("Parent")); await vm.RefreshSourcesAsync();
        Assert.Equal(2, vm.All.Count); Assert.DoesNotContain(vm.All, p => p.Name == "a.jpg");
    }
}
