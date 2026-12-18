using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.ExportUI;
using AlbumSelector.Mobile;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public class TagFavouriteTests
{
    [Theory]
    [InlineData("Family", "family")]
    [InlineData(" FAM ", "fam")]
    [InlineData("café", "CAFE\u0301")]
    public void TagColoursAndFiltersIgnoreCaseAndRetainCompleteNames(string a, string b)
    {
        Assert.Equal(PhotoTags.Colour(a), PhotoTags.Colour(b));
        var photo = new Photo { Tags = " " + a + ", Candid; " + b + "\nA very long complete tag name" };
        Assert.True(PhotoTags.Contains(photo, b)); Assert.Equal(3, PhotoTags.Parse(photo.Tags).Count);
        Assert.Contains("A Very Long Complete Tag Name", PhotoTags.Parse(photo.Tags));
        Assert.False(PhotoTags.Contains(new Photo { Tags = "family portraits" }, "family"));
    }

    private static void Click(Window window, Control control, bool touch = false)
    {
        control.BringIntoView(); window.UpdateLayout();
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        if (touch) { using var pointer = window.TouchBegin(point); window.TouchEnd(pointer, point); }
        else { window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); }
    }
    private static async Task Wait(Func<bool> condition) { for (int i = 0; i < 150 && !condition(); i++) await Task.Delay(20, TestContext.Current.CancellationToken); Assert.True(condition()); }

    [AvaloniaFact]
    public async Task DesktopFavouriteTagClickAndCombinedFiltersPersistWithoutColourOrRejectedUi()
    {
        using var files = new TestFolder(); foreach (string file in new[] { "a.jpg", "b.jpg", "c.jpg" }) files.Image(file);
        var window = new MainWindow { Width = 1440, Height = 900, RequestedThemeVariant = ThemeVariant.Dark }; var vm = window.ViewModel; string project = files.File("project.albumproject");
        await vm.OpenProjectAsync(project); await vm.AddFolderAsync(files.Path);
        var p = vm.All.OrderBy(p => p.Name).ToArray(); p[0].Tags = "Family, Candid"; p[1].Tags = "FAMILY, Group"; p[2].Tags = "family portraits";
        p[0].Rating = 3; p[1].Rating = 5; p[0].Colour = "cyan"; p[0].IsRejected = true; p[1].IsSelected = true; vm.Current = p[0]; vm.RefreshView();
        try
        {
            p[0].Category = "FAMILY PHOTOS"; p[1].Category = "family photos";
            vm.CurrentCategory = "fAmIlY pHoToS"; Assert.Equal(2, vm.Visible.Count);
            vm.CurrentCategory = null; vm.TagFilter = "fAMILY"; Assert.Equal(2, vm.Visible.Count); vm.TagFilter = null;
            window.Show(); window.UpdateLayout();
            vm.Search = "a.jpg"; await Wait(() => vm.Visible.Count == 1); window.UpdateLayout();
            Click(window, window.FindControl<Button>("ClearSearchButton")!); await Wait(() => vm.Visible.Count == 3);
            Assert.Equal("", vm.Search); Assert.False(window.FindControl<Button>("ClearSearchButton")!.IsVisible);
            var direction = window.FindControl<ToggleButton>("SortDirectionButton")!;
            foreach (string sort in new[] { "Filename", "Rating", "Size" })
            {
                vm.Sort = sort; var ascending = vm.Visible.ToArray(); Assert.Equal("↑ Asc", direction.Content);
                Click(window, direction); Assert.True(vm.Descending); Assert.Equal("↓ Desc", direction.Content); Assert.Equal(ascending.Reverse(), vm.Visible);
                Click(window, direction); Assert.False(vm.Descending); Assert.Equal(ascending, vm.Visible);
            }
            vm.Sort = "Filename"; window.UpdateLayout();
            Assert.DoesNotContain("Rejected", vm.Filters);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<CheckBox>(), c => Equals(c.Content, "Rejected"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBox>(), t => t.PlaceholderText?.Contains("Colour", StringComparison.OrdinalIgnoreCase) == true);
            PhotoTile Tile(Photo photo) => window.GetVisualDescendants().OfType<PhotoTile>().Single(t => ReferenceEquals(t.DataContext, photo));
            var heart = Tile(p[0]).GetVisualDescendants().OfType<FavouriteButton>().Single(); Click(window, heart);
            Assert.True(p[0].IsFavourite); Assert.False(p[0].IsSelected); Assert.Empty(window.OwnedWindows);
            var tile = Tile(p[0]); var meta = tile.GetVisualDescendants().OfType<ThumbnailMetadata>().Single();
            var rating = meta.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "ThumbnailRating");
            var chips = meta.GetVisualDescendants().OfType<Button>().Where(b => b.Name == "TagChip").ToArray(); Assert.Equal(2, chips.Length);
            Assert.InRange(Math.Abs(chips[0].TranslatePoint(default, meta)!.Value.Y - rating.TranslatePoint(default, meta)!.Value.Y), 0, 6);
            var equivalent = Tile(p[1]).GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, "Family")); Assert.Equal(((SolidColorBrush)chips[0].Background!).Color, ((SolidColorBrush)equivalent.Background!).Color);
            await Wait(() => Tile(p[0]).GetVisualDescendants().OfType<Image>().Single().Source is not null); window.UpdateLayout();
            var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
            using (var bitmap = new RenderTargetBitmap(new PixelSize((int)tile.Bounds.Width, (int)tile.Bounds.Height), new Vector(96, 96))) { bitmap.Render(tile); bitmap.Save(Path.Combine(root!.FullName, "artifacts", "TAG-FAVOURITE-CARD.png")); }
            Click(window, chips[0]); await Wait(() => vm.Visible.Count == 2); Assert.NotNull(vm.TagFilter);
            vm.SetFilterCommand.Execute("5 stars"); Assert.Equal(p[1], Assert.Single(vm.Visible));
            vm.SetFilterCommand.Execute("Unselected"); Assert.Equal(p[0], Assert.Single(vm.Visible));
            vm.TagFilter = null; vm.SetFilterCommand.Execute("Favourites"); window.UpdateLayout(); Assert.Equal(p[0], Assert.Single(vm.Visible));
            Click(window, Tile(p[0]).GetVisualDescendants().OfType<FavouriteButton>().Single()); await Wait(() => vm.Visible.Count == 0);
            p[0].IsFavourite = true; await vm.FlushAsync(); await vm.OpenProjectAsync(project);
            var saved = vm.All.Single(photo => photo.Name == "a.jpg"); Assert.True(saved.IsFavourite); Assert.True(saved.IsRejected); Assert.Equal("cyan", saved.Colour); Assert.Equal("Family, Candid", saved.Tags);
        }
        finally { var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.SetResult(); window.Close(); await closed.Task; }
    }

    [AvaloniaFact]
    public async Task MobileTagAndFavouriteActionsFilterCaseInsensitivelyAndSave()
    {
        using var files = new TestFolder(); var image = files.Image(); string directory = files.File("workspace");
        await using (var vm = new MobileWorkspace(directory))
        {
            var source = new PhotoSource("s", "Test", "content://test", "mobile-folder");
            foreach (string path in new[] { "a.jpg", "b.jpg" }) await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, path, path), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default, source, path);
            vm.Photos[0].Tags = "Fam, Candid"; vm.Photos[1].Tags = "FAM"; vm.Photos[0].Rating = 2; vm.Photos[1].Rating = 5; vm.Current = vm.Photos[0]; await vm.SaveAsync(); vm.Refresh();
            vm.Photos[0].Category = "FAMILY PHOTOS"; vm.Photos[1].Category = "family photos";
            vm.CategoryFilter = "fAmIlY pHoToS"; Assert.Equal(2, vm.Visible.Count); vm.CategoryFilter = null;
            vm.TagFilter = "fAM"; Assert.Equal(2, vm.Visible.Count); vm.TagFilter = null;
            var view = new MobileView { DataContext = vm }; var window = new Window { Content = view, Width = 400, Height = 820 };
            try
            {
                window.Show(); window.UpdateLayout();
                vm.Search = "a.jpg"; Assert.Single(vm.Visible); window.UpdateLayout();
                Click(window, view.FindControl<Button>("ClearSearchButton")!, true); Assert.Equal("", vm.Search); Assert.Equal(2, vm.Visible.Count);
                var direction = view.FindControl<ToggleButton>("SortDirectionButton")!;
                foreach (string sort in new[] { "Filename", "Rating", "Size" })
                {
                    vm.Sort = sort; var ascending = vm.Visible.ToArray(); Assert.Equal("↑ Asc", direction.Content);
                    Click(window, direction, true); Assert.True(vm.Descending); Assert.Equal("↓ Desc", direction.Content); Assert.Equal(ascending.Reverse(), vm.Visible);
                    Click(window, direction, true); Assert.False(vm.Descending); Assert.Equal(ascending, vm.Visible);
                }
                vm.Sort = "Filename"; window.UpdateLayout();
                var tile = view.GetVisualDescendants().OfType<MobileTile>().First(t => ReferenceEquals(t.DataContext, vm.Photos[0]));
                Click(window, tile.GetVisualDescendants().OfType<FavouriteButton>().Single(), true); Assert.True(vm.Photos[0].IsFavourite); Assert.False(vm.Photos[0].IsSelected);
                var chip = view.GetVisualDescendants().OfType<ThumbnailMetadata>().Single(m => ReferenceEquals(m.Photo, vm.Photos[0])).GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, "Fam"));
                Click(window, chip, true); await Wait(() => vm.HasTagFilter); Assert.Equal(2, vm.Visible.Count);
                vm.Section = "5 stars"; Assert.Equal(vm.Photos[1], Assert.Single(vm.Visible));
                vm.Section = "Favourites"; Assert.Equal(vm.Photos[0], Assert.Single(vm.Visible));
                Assert.DoesNotContain(view.GetVisualDescendants().OfType<CheckBox>(), c => Equals(c.Content, "Rejected"));
                Assert.DoesNotContain(view.GetVisualDescendants().OfType<TextBox>(), t => t.PlaceholderText?.Contains("Colour", StringComparison.OrdinalIgnoreCase) == true);
                await vm.SaveAsync();
            }
            finally { window.Close(); }
        }
        await using var saved = new MobileWorkspace(directory); await saved.InitializeAsync(); Assert.True(saved.Photos[0].IsFavourite); Assert.Equal("Fam, Candid", saved.Photos[0].Tags);
    }
}
