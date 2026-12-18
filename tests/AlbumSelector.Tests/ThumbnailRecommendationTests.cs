using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class ThumbnailRecommendationTests
{
    [AvaloniaFact]
    public async Task LegacyDuplicateScanShowsOneBestChoiceWithoutChangingViewOrSelection()
    {
        using var folder = new TestFolder(); var first = folder.Image("one.jpg"); File.Copy(first.Path, folder.File("copy.jpg")); folder.Image("unique.jpg", SkiaSharp.SKColors.Red);
        var window = new MainWindow(); var vm = window.ViewModel; string project = folder.File("duplicates.albumproject");
        try
        {
            await vm.OpenProjectAsync(project); await vm.AddFolderAsync(folder.Path); string view = vm.ViewTitle;
            await vm.FindDuplicatesCommand.ExecuteAsync(null); window.Show(); window.UpdateLayout();
            Assert.Equal(view, vm.ViewTitle); Assert.Equal(3, vm.Visible.Count);
            foreach (var tile in window.GetVisualDescendants().OfType<PhotoTile>())
            {
                var photo = (Photo)tile.DataContext!; var badge = tile.GetVisualDescendants().OfType<TextBlock>().Single(b => b.Name == "BestChoiceBadge");
                Assert.Equal("★", badge.Text); Assert.Equal(photo.Name == "copy.jpg", badge.IsVisible);
                Assert.DoesNotContain(tile.GetVisualDescendants().OfType<TextBlock>(), b => b.Name == "DuplicateBadge"); Assert.False(photo.IsSelected);
            }
            Assert.Single(vm.All.Where(vm.IsBestChoice));
        }
        finally
        {
            var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult();
            if (window.IsVisible) { window.Close(); await closed.Task.WaitAsync(TimeSpan.FromSeconds(10)); } else await vm.DisposeAsync();
        }
        var reopened = new MainViewModel();
        try { await reopened.OpenProjectAsync(project); Assert.Equal("copy.jpg", Assert.Single(reopened.All.Where(reopened.IsBestChoice)).Name); }
        finally { await reopened.DisposeAsync(); }
    }
    [AvaloniaFact]
    public async Task RecommendationIsShownOnTheThumbnailAndManualOverrideMovesItWithoutSelectingPhotos()
    {
        using var folder = new TestFolder(); for (int i = 0; i < 3; i++) folder.Image($"photo{i}.jpg");
        var window = new MainWindow(); var vm = window.ViewModel; string project = folder.File("badges.albumproject");
        try
        {
            await vm.OpenProjectAsync(project); await vm.AddFolderAsync(folder.Path);
            var photos = vm.All.OrderBy(p => p.Name).ToArray();
            photos[0].SimilarGroup = photos[1].SimilarGroup = "similar"; photos[0].Quality = 90; photos[1].Quality = 80; photos[2].Quality = 99;
            window.DisplayAnalysisResults(new BestShotAnalysis([new("similar", photos.Take(2).ToArray(), photos[0], "Highest quality")], [], [], [], [])); window.Show(); window.UpdateLayout();
            Assert.Equal("All photographs", vm.ViewTitle); Assert.Equal(3, vm.Visible.Count); Assert.Empty(window.OwnedWindows);
            PhotoTile Tile(Photo photo) => window.GetVisualDescendants().OfType<PhotoTile>().Single(t => ReferenceEquals(t.DataContext, photo));
            bool Badge(Photo photo) => Tile(photo).GetVisualDescendants().OfType<TextBlock>().Single(b => b.Name == "BestChoiceBadge").IsVisible;
            Assert.True(Badge(photos[0])); Assert.False(Badge(photos[1])); Assert.False(Badge(photos[2]));
            var originalTile = Tile(photos[1]); vm.Bulk(photos.Take(2), p => p.BestShotOverride = p == photos[1]); window.UpdateLayout();
            Assert.False(Badge(photos[0])); Assert.True(Badge(photos[1])); Assert.Same(originalTile, Tile(photos[1]));
            Assert.All(photos, p => Assert.False(p.IsSelected));
            await vm.PersistAnalysisAsync();
        }
        finally
        {
            var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult();
            if (window.IsVisible) { window.Close(); await closed.Task.WaitAsync(TimeSpan.FromSeconds(10)); } else await vm.DisposeAsync();
        }
        var reopened = new MainViewModel();
        try { await reopened.OpenProjectAsync(project); Assert.True(reopened.IsBestChoice(reopened.All.Single(p => p.Name == "photo1.jpg"))); }
        finally { await reopened.DisposeAsync(); }
    }
}
