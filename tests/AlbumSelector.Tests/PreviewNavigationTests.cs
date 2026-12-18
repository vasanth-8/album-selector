using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using System.Collections.Specialized;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class PreviewNavigationTests
{
    private static T Control<T>(ViewerWindow viewer, string name) where T : Avalonia.Controls.Control =>
        viewer.GetLogicalDescendants().OfType<T>().Single(c => c.Name == name);

    [AvaloniaFact]
    public async Task KeepInFavouritesDoesNotResetRowsOrReloadAnyVisibleThumbnail()
    {
        using var folder = new TestFolder(); for (int i = 0; i < 8; i++) folder.Image($"IMG{i}.jpg");
        var window = new MainWindow(); await window.ViewModel.OpenProjectAsync(folder.File("review.albumproject")); await window.ViewModel.AddFolderAsync(folder.Path);
        var vm = window.ViewModel; vm.Bulk(vm.All, p => p.IsFavourite = true); vm.SetFilterCommand.Execute("Favourites"); vm.Current = vm.Visible[0];
        window.Show(); window.UpdateLayout(); await Task.Delay(150, TestContext.Current.CancellationToken); window.UpdateLayout();
        var rows = vm.Rows.ToArray(); var tiles = window.GetVisualDescendants().OfType<PhotoTile>().ToArray(); Assert.NotEmpty(tiles);
        var images = tiles.Select(t => t.GetVisualDescendants().OfType<Image>().Single()).ToArray();
        for (int i = 0; images.Any(i => i.Source is null) && i < 100; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.All(images, image => Assert.NotNull(image.Source)); var bitmaps = images.Select(i => i.Source).ToArray();
        int rowChanges = 0; vm.Rows.CollectionChanged += (_, _) => rowChanges++;
        var tile = tiles.Single(t => ReferenceEquals(t.DataContext, vm.Current)); var keep = tile.GetVisualDescendants().OfType<CheckBox>().Single();
        var point = keep.TranslatePoint(new Point(keep.Bounds.Width / 2, keep.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
        await Task.Delay(50, TestContext.Current.CancellationToken); window.UpdateLayout();
        Assert.True(vm.Current!.IsSelected); Assert.Equal(0, rowChanges);
        Assert.Equal(rows, vm.Rows); Assert.Equal(tiles, window.GetVisualDescendants().OfType<PhotoTile>());
        for (int i = 0; i < images.Length; i++) Assert.Same(bitmaps[i], images[i].Source);
        var gallery = window.FindControl<ListBox>("Gallery")!; gallery.SelectedIndex = 0; window.UpdateLayout();
        var row = gallery.GetVisualDescendants().OfType<ListBoxItem>().First();
        var presenter = row.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First(p => ReferenceEquals(p.TemplatedParent, row));
        Assert.True(presenter.Background is Avalonia.Media.ISolidColorBrush brush && brush.Color.A == 0);
        await vm.FlushAsync(); await CloseMain(window);
    }

    [AvaloniaFact]
    public async Task FilteredRemovalKeepsSurvivingTileBitmapsAndUpdatesThePreviewCurrent()
    {
        using var folder = new TestFolder(); for (int i = 0; i < 3; i++) folder.Image($"IMG{i}.jpg");
        var window = new MainWindow(); var vm = window.ViewModel;
        try
        {
            await vm.OpenProjectAsync(folder.File("filtered.albumproject")); await vm.AddFolderAsync(folder.Path);
            vm.Bulk(vm.All, p => p.IsSelected = true); vm.SetFilterCommand.Execute("Selected"); vm.Current = vm.Visible[0];
            window.Show(); window.UpdateLayout(); await Task.Delay(150, TestContext.Current.CancellationToken);
            var survivor = vm.Visible[1]; var tile = window.GetVisualDescendants().OfType<PhotoTile>().Single(t => ReferenceEquals(t.DataContext, survivor));
            var image = tile.GetVisualDescendants().OfType<Image>().Single();
            for (int i = 0; image.Source is null && i < 100; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            var bitmap = image.Source; Assert.NotNull(bitmap); double tileWidth = tile.Bounds.Width;
            var viewer = new ViewerWindow(vm); viewer.Show(window); viewer.UpdateLayout();
            var keep = Control<CheckBox>(viewer, "KeepPreviewPhoto"); Assert.True(keep.IsChecked); keep.IsChecked = false;
            for (int i = 0; (vm.Visible.Count != 2 || keep.IsChecked != true) && i < 200; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            window.UpdateLayout(); viewer.UpdateLayout();
            Assert.Equal(2, vm.Visible.Count); Assert.Same(survivor, vm.Current);
            Assert.Same(tile, window.GetVisualDescendants().OfType<PhotoTile>().Single(t => ReferenceEquals(t.DataContext, survivor)));
            Assert.Same(bitmap, image.Source);
            Assert.Equal(tileWidth, tile.Bounds.Width, 1);
            keep.IsChecked = false;
            for (int i = 0; (vm.Visible.Count != 1 || keep.IsChecked != true) && i < 200; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Single(vm.Visible); Assert.True(keep.IsChecked);
            keep.IsChecked = false;
            for (int i = 0; vm.Visible.Count != 0 && i < 200; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Empty(vm.Visible); Assert.Null(vm.Current); Assert.False(keep.IsEnabled);
            vm.UndoCommand.Execute(null); Assert.Single(vm.Visible); Assert.Same(vm.Visible[0], vm.Current);
            viewer.Close(); await vm.FlushAsync();
        }
        finally
        {
            foreach (var owned in window.OwnedWindows.ToArray()) owned.Close();
            if (window.IsVisible) await CloseMain(window); else await vm.DisposeAsync();
        }
    }

    [AvaloniaFact]
    public async Task PreviewArrowsNavigateExactlyOnceWithButtonCheckboxOrFilmstripFocused()
    {
        using var folder = new TestFolder(); for (int i = 0; i < 4; i++) folder.Image($"IMG{i}.jpg");
        var vm = new MainViewModel(new UserPreferences()); await vm.OpenProjectAsync(folder.File("keys.albumproject")); await vm.AddFolderAsync(folder.Path); vm.Current = vm.Visible[0];
        var viewer = new ViewerWindow(vm); viewer.Show(); viewer.UpdateLayout();
        var next = Control<Button>(viewer, "NextPhoto"); var keep = Control<CheckBox>(viewer, "KeepPreviewPhoto"); var strip = Control<ListBox>(viewer, "PreviewFilmstrip");
        next.Focus(); viewer.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None); viewer.KeyReleaseQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        Assert.Same(vm.Visible[1], vm.Current); Assert.Same(Control<Image>(viewer, "PreviewImage"), viewer.FocusManager!.GetFocusedElement());
        keep.Focus(); viewer.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None); viewer.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Assert.True(vm.Visible[1].IsSelected); Assert.False(vm.Visible[0].IsSelected); Assert.True(keep.IsChecked);
        viewer.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None); viewer.KeyReleaseQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        Assert.Same(vm.Visible[2], vm.Current); Assert.False(keep.IsChecked); Assert.Same(vm.Current, strip.SelectedItem);
        strip.Focus(); viewer.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None); viewer.KeyReleaseQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        Assert.Same(vm.Visible[1], vm.Current); Assert.True(keep.IsChecked);
        strip.SelectedIndex = 3; Assert.Same(vm.Visible[3], vm.Current); Assert.False(next.IsEnabled);
        viewer.Close(); await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task ReviewEditsRefreshOnlyWhenMembershipOrSortChangesAndDoNotResetRows()
    {
        using var folder = new TestFolder(); folder.Image("a.jpg"); folder.Image("b.jpg");
        var vm = new MainViewModel(new UserPreferences()); await vm.OpenProjectAsync(folder.File("sort.albumproject")); await vm.AddFolderAsync(folder.Path);
        int resets = 0; vm.Rows.CollectionChanged += (_, e) => { if (e.Action == NotifyCollectionChangedAction.Reset) resets++; };
        var original = vm.Rows[0]; var rated = vm.All.Single(p => p.Name == "a.jpg");
        vm.Sort = "Rating"; rated.Rating = 5; await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { }, Avalonia.Threading.DispatcherPriority.Background);
        Assert.Equal("b.jpg", vm.Visible[0].Name); Assert.Same(original, vm.Rows[0]);
        vm.Search = "chosen"; vm.RefreshView(); Assert.Empty(vm.Visible);
        rated.Tags = "chosen"; await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { }, Avalonia.Threading.DispatcherPriority.Background); Assert.Single(vm.Visible);
        Assert.Same(rated, vm.Visible[0]);
        Assert.Equal(0, resets); await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task FilmstripVirtualisesLargeCollectionAndRendersReadablePreviewControls()
    {
        using var folder = new TestFolder(); var path = folder.File("large.albumproject");
        var first = folder.Image("seed.jpg");
        await using (var store = new ProjectStore(path))
        {
            await store.InitialiseAsync(); await store.AddSourceAsync(new("s", "Synthetic", folder.Path));
            await store.UpsertPhotosAsync(Enumerable.Range(0, 10000).Select(i => new Photo { SourceId = "s", Path = first.Path, RelativePath = $"IMG{i:D5}.jpg", Size = first.Size, ModifiedUtc = first.ModifiedUtc }));
        }
        var vm = new MainViewModel(new UserPreferences()); await vm.OpenProjectAsync(path); vm.Current = vm.Visible[5000];
        var viewer = new ViewerWindow(vm); viewer.Show(); viewer.UpdateLayout(); await Task.Delay(200, TestContext.Current.CancellationToken); viewer.UpdateLayout();
        Assert.InRange(viewer.GetVisualDescendants().OfType<FilmstripTile>().Count(), 1, 100);
        Assert.Same(vm.Current, Control<ListBox>(viewer, "PreviewFilmstrip").SelectedItem);
        Assert.Contains(viewer.GetVisualDescendants().OfType<FilmstripTile>(), tile => ReferenceEquals(tile.DataContext, vm.Current));
        Assert.True(Control<CheckBox>(viewer, "KeepPreviewPhoto").IsVisible);
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        using var image = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1160, 820), new Vector(96, 96)); image.Render(viewer);
        image.Save(Path.Combine(root!.FullName, "artifacts", "PREVIEW-FILMSTRIP.png"));
        viewer.Close(); await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task VisiblePreviewButtonsNavigateFitAndKeepRealLicensedPhotographs()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        using var folder = new TestFolder();
        foreach (string name in new[] { "astronaut.png", "chelsea.png", "coffee.png" })
            File.Copy(Path.Combine(root!.FullName, "tests", "AlbumSelector.Tests", "Fixtures", name), folder.File(name));
        var vm = new MainViewModel(new UserPreferences()); await vm.OpenProjectAsync(folder.File("photographs.albumproject")); await vm.AddFolderAsync(folder.Path);
        vm.Current = vm.Visible[0]; var viewer = new ViewerWindow(vm); viewer.Show(); viewer.UpdateLayout();
        var next = Control<Button>(viewer, "NextPhoto"); var point = next.TranslatePoint(new Point(next.Bounds.Width / 2, next.Bounds.Height / 2), viewer)!.Value;
        viewer.MouseDown(point, MouseButton.Left); viewer.MouseUp(point, MouseButton.Left);
        Assert.Equal("chelsea.png", vm.Current!.Name);
        var keep = Control<CheckBox>(viewer, "KeepPreviewPhoto"); keep.IsChecked = true; Assert.True(vm.Current.IsSelected);
        for (int i = 0; vm.Preview is null && i < 100; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.NotNull(vm.Preview);
        var image = Control<Image>(viewer, "PreviewImage"); double fit = image.Width;
        Control<Button>(viewer, "ZoomIn").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Assert.True(image.Width > fit);
        Control<Button>(viewer, "FitPhoto").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Assert.Equal(fit, image.Width, 1);
        viewer.UpdateLayout(); await Task.Delay(100, TestContext.Current.CancellationToken); viewer.UpdateLayout();
        using var render = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1160, 820), new Vector(96, 96)); render.Render(viewer);
        render.Save(Path.Combine(root!.FullName, "artifacts", "PREVIEW-PHOTOGRAPHS.png"));
        viewer.Close(); await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task ExplicitSourceRescanStillReloadsChangedImagesWithoutLosingSelections()
    {
        using var folder = new TestFolder(); folder.Image("a.jpg");
        var window = new MainWindow(); var vm = window.ViewModel;
        try
        {
            await vm.OpenProjectAsync(folder.File("rescan.albumproject")); await vm.AddFolderAsync(folder.Path);
            vm.Current = vm.Visible[0]; vm.Current.IsSelected = true; window.Show(); window.UpdateLayout();
            var viewer = new ViewerWindow(vm); viewer.Show(window); viewer.UpdateLayout();
            var tile = window.GetVisualDescendants().OfType<PhotoTile>().Single(); var thumbnail = tile.GetVisualDescendants().OfType<Image>().Single();
            // The filmstrip also decodes the original asynchronously. Wait for that reader before replacing the fixture.
            var stripImage = viewer.GetVisualDescendants().OfType<FilmstripTile>().Single().GetVisualDescendants().OfType<Image>().Single();
            for (int i = 0; (thumbnail.Source is null || vm.Preview is null || stripImage.Source is null) && i < 100; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            var previousThumbnail = thumbnail.Source; var previousPreview = vm.Preview; var original = vm.Current;
            Assert.NotNull(previousThumbnail); Assert.NotNull(previousPreview);
            Assert.NotNull(stripImage.Source);
            folder.Image("a.jpg", SkiaSharp.SKColors.Red); File.SetLastWriteTimeUtc(original.Path, original.ModifiedUtc.AddSeconds(5));
            await vm.AddFolderAsync(folder.Path);
            for (int i = 0; (thumbnail.Source is null || vm.Preview is null) && i < 100; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Same(original, vm.Current); Assert.True(original.IsSelected); Assert.NotNull(thumbnail.Source); Assert.NotNull(vm.Preview);
            Assert.NotSame(previousThumbnail, thumbnail.Source); Assert.NotSame(previousPreview, vm.Preview);
            using var bytes = new MemoryStream(); vm.Preview!.Save(bytes); bytes.Position = 0; using var decoded = SkiaSharp.SKBitmap.Decode(bytes);
            Assert.InRange(decoded.GetPixel(decoded.Width / 2, decoded.Height / 2).Red, (byte)240, (byte)255);
            viewer.Close(); await vm.FlushAsync();
        }
        finally
        {
            foreach (var owned in window.OwnedWindows.ToArray()) owned.Close();
            if (window.IsVisible) await CloseMain(window); else await vm.DisposeAsync();
        }
    }

    private static async Task CloseMain(MainWindow window)
    {
        var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
}
