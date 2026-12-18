using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.ExportUI;
using AlbumSelector.Mobile;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public class OrganiseMetadataTests
{
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static async Task Wait(Func<bool> condition) { for (int i = 0; i < 100 && !condition(); i++) await Task.Delay(20, TestContext.Current.CancellationToken); Assert.True(condition()); }

    [AvaloniaFact]
    public async Task DesktopStarsAndThumbnailMetadataUpdateAndCategoryManagementChangesHiddenPhotos()
    {
        using var files = new TestFolder(); files.Image("A/a.jpg"); files.Image("B/b.jpg"); files.Image("Other/c.jpg");
        var window = new MainWindow(); var vm = window.ViewModel; string project = files.File("project.albumproject");
        await vm.OpenProjectAsync(project); await vm.AddFolderAsync(files.Path);
        var first = vm.All.Single(p => p.Name == "a.jpg"); var second = vm.All.Single(p => p.Name == "b.jpg"); first.Category = second.Category = "Family";
        first.Tags = "family, candid"; first.Colour = "Red"; vm.Current = first; window.Show(); window.UpdateLayout();
        try
        {
            var rating = window.FindControl<StarRating>("PhotoRating")!; var star = rating.Children.OfType<Button>().Single(b => b.Name == "RatingStar4");
            Click(star); Assert.Equal(4, first.Rating);
            var tile = window.GetVisualDescendants().OfType<PhotoTile>().Single(t => ReferenceEquals(t.DataContext, first));
            var metadata = tile.GetVisualDescendants().OfType<ThumbnailMetadata>().Single();
            Assert.Contains("★★★★", metadata.GetVisualDescendants().OfType<TextBlock>().Single(b => b.Name == "ThumbnailRating").Text);
            Assert.Contains(metadata.GetVisualDescendants().OfType<Button>(), b => b.Name == "TagChip" && Equals(b.Tag, "Family"));
            Assert.DoesNotContain(metadata.GetVisualDescendants().OfType<TextBlock>(), b => b.Name == "ThumbnailColour");
            Click(star); Assert.Equal(0, first.Rating); Click(star); Assert.Equal(4, first.Rating);
            var category = window.FindControl<CategoryEntry>("PhotoCategoryEntry")!;
            Assert.True(category.TranslatePoint(default, window)!.Value.Y < rating.TranslatePoint(default, window)!.Value.Y);
            var tags = window.FindControl<TextBox>("PhotoTagsInput")!;
            Assert.True(category.TranslatePoint(default, window)!.Value.Y < tags.TranslatePoint(default, window)!.Value.Y);
            Assert.True(tags.TranslatePoint(default, window)!.Value.Y + tags.Bounds.Height <= rating.TranslatePoint(default, window)!.Value.Y);
            vm.CurrentFolder = vm.Folders.Single(f => f.RelativePath == "A"); Assert.Single(vm.Visible);
            Click(window.FindControl<Button>("ManagePhotoCategories")!);
            var dialog = window.OwnedWindows.Single(w => w.Title == "Manage categories"); dialog.UpdateLayout();
            var picker = dialog.GetVisualDescendants().OfType<ComboBox>().Single(); picker.SelectedItem = "Family";
            dialog.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "CategoryNewName").Text = "Couples";
            Click(dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RenameCategoryEverywhere"));
            await Wait(() => first.Category == "Couples" && second.Category == "Couples" && Equals(picker.SelectedItem, "Couples") && dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RenameCategoryEverywhere").IsEnabled);
            Assert.Single(vm.Visible); Assert.Equal("", vm.All.Single(p => p.Name == "c.jpg").Category);
            Click(dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RemoveCategoryEverywhere"));
            await Wait(() => first.Category == "" && second.Category == "" && dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RemoveCategoryEverywhere").IsEnabled);
            vm.UndoCommand.Execute(null); Assert.Equal("Couples", first.Category); Assert.Equal("Couples", second.Category); Assert.Equal(4, first.Rating);
            dialog.Close(); await vm.FlushAsync(); await vm.OpenProjectAsync(project); Assert.Equal(2, vm.All.Count(p => p.Category == "Couples"));
            Assert.All(vm.All, p => Assert.True(File.Exists(p.Path)));
        }
        finally { foreach (var dialog in window.OwnedWindows.ToArray()) dialog.Close(); var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.SetResult(); window.Close(); await closed.Task; }
    }

    [AvaloniaFact]
    public async Task MobileStarsMetadataAndGlobalCategoryChangesPersistAndCanUndoRemoval()
    {
        using var files = new TestFolder(); var image = files.Image(); string directory = files.File("workspace");
        await using (var vm = new MobileWorkspace(directory))
        {
            var source = new PhotoSource("folder", "Wedding", "content://project", "mobile-folder");
            foreach (string name in new[] { "A/a.jpg", "B/b.jpg" }) await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, name, name), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default, source, name);
            await vm.BulkReviewAsync(vm.Photos, p => p.Category = "Family"); vm.Current = vm.Photos[0];
            vm.Current.Tags = "party"; vm.Current.Colour = "Blue";
            var view = new MobileView { DataContext = vm }; var window = new Window { Content = view, Width = 360, Height = 760 }; window.Show(); window.UpdateLayout();
            try
            {
                var stars = view.FindControl<StarRating>("PhotoRating")!;
                var tags = view.FindControl<TextBox>("PhotoTagsInput")!;
                var category = view.FindControl<CategoryEntry>("PhotoCategoryEntry")!;
                Assert.True(category.TranslatePoint(default, view)!.Value.Y < tags.TranslatePoint(default, view)!.Value.Y);
                Assert.True(tags.TranslatePoint(default, view)!.Value.Y + tags.Bounds.Height <= stars.TranslatePoint(default, view)!.Value.Y);
                var star = stars.Children.OfType<Button>().Single(b => b.Name == "RatingStar5"); Click(star); Assert.Equal(5, vm.Current.Rating); Click(star); Assert.Equal(0, vm.Current.Rating); Click(star);
                var metadata = view.GetVisualDescendants().OfType<ThumbnailMetadata>().Single(m => ReferenceEquals(m.Photo, vm.Current));
                Assert.Contains("★★★★★", metadata.GetVisualDescendants().OfType<TextBlock>().Single(b => b.Name == "ThumbnailRating").Text);
                vm.CurrentFolder = new("folder", "A"); Assert.Single(vm.Visible);
                Assert.Equal(2, await vm.ChangeCategoryAsync("Family", "Wedding")); Assert.All(vm.Photos, p => Assert.Equal("Wedding", p.Category));
                Assert.Equal(2, await vm.ChangeCategoryAsync("Wedding", null)); Assert.All(vm.Photos, p => Assert.Equal("", p.Category));
                await vm.UndoAsync(); Assert.All(vm.Photos, p => Assert.Equal("Wedding", p.Category)); await vm.SaveAsync();
            }
            finally { window.Close(); }
        }
        await using var restored = new MobileWorkspace(directory); await restored.InitializeAsync(); Assert.All(restored.Photos, p => Assert.Equal("Wedding", p.Category)); Assert.Contains(restored.Photos, p => p.Rating == 5 && p.Tags == "Party" && p.Colour == "Blue");
    }
}
