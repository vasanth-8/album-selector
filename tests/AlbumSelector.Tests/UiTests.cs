using AlbumSelector.App;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(AlbumSelector.Tests.TestAppBuilder))]

namespace AlbumSelector.Tests;

public static class TestAppBuilder
{
    private static readonly string TestDataDirectory = Path.Combine(Path.GetTempPath(), "AlbumSelector.Tests", "Session-" + Environment.ProcessId + "-" + Guid.NewGuid().ToString("N"));
    [System.Runtime.CompilerServices.ModuleInitializer]
    public static void InitializeTestEnvironment() => Environment.SetEnvironmentVariable("ALBUMSELECTOR_DATA", TestDataDirectory);
    public static AppBuilder BuildAvaloniaApp()
    {
        InitializeTestEnvironment();
        return AppBuilder.Configure<AlbumSelector.App.App>().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).UseSkia();
    }
}

public class UiTests
{
    private static async Task CloseAsync(Window window)
    {
        var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
    [AvaloniaFact]
    public void MainWindowLoadsRealCompiledXaml()
    {
        var window = new MainWindow(); window.Show(); Assert.NotNull(window.FindControl<ListBox>("Gallery"));
        Assert.True(window.ViewModel.IsEmpty); Assert.Contains(window.GetVisualDescendants(), c => c is Button b && b.Content?.ToString() == "Add folder"); window.Close();
    }

    [AvaloniaFact]
    public async Task ReviewStateSynchronisesAndAutosaveRestores()
    {
        using var folder = new TestFolder(); folder.Image("Family/IMG2.jpg"); folder.Image("Family/IMG10.jpg");
        var vm = new MainViewModel(new UserPreferences()); await vm.OpenProjectAsync(folder.File("review.albumproject")); await vm.AddFolderAsync(folder.Path);
        Assert.Equal(2, vm.Visible.Count); Assert.Equal("IMG2.jpg", vm.Visible[0].Name);
        vm.Current = vm.Visible[0]; vm.ToggleCurrent(); vm.Current.Category = "Album"; vm.Current.Rating = 4; await vm.FlushAsync();
        vm.SetFilterCommand.Execute("Selected"); Assert.Single(vm.Visible); Assert.True(vm.Current.IsSelected);
        vm.SetFilterCommand.Execute("All photos"); vm.Navigate(1); Assert.Equal("IMG10.jpg", vm.Current.Name);
        vm.Search = "IMG10"; vm.RefreshView(); Assert.Single(vm.Visible);
        await vm.OpenProjectAsync(folder.File("review.albumproject"));
        var restored = Assert.Single(vm.All, p => p.IsSelected); Assert.Equal("Album", restored.Category); Assert.Equal(4, restored.Rating);
        await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task BulkUndoRedoRestoresSelections()
    {
        using var folder = new TestFolder(); folder.Image("IMG1.jpg"); folder.Image("IMG2.jpg"); var vm = new MainViewModel(new UserPreferences());
        await vm.OpenProjectAsync(folder.File("undo.albumproject")); await vm.AddFolderAsync(folder.Path);
        vm.SelectVisibleCommand.Execute(null); Assert.All(vm.All, p => Assert.True(p.IsSelected));
        vm.UndoCommand.Execute(null); Assert.All(vm.All, p => Assert.False(p.IsSelected));
        vm.RedoCommand.Execute(null); Assert.All(vm.All, p => Assert.True(p.IsSelected)); await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task SingleSelectionUndoRestoresPriorStateAndOrder()
    {
        using var folder = new TestFolder(); folder.Image(); var vm = new MainViewModel(new UserPreferences());
        await vm.OpenProjectAsync(folder.File("single.albumproject")); await vm.AddFolderAsync(folder.Path);
        vm.Current = vm.Visible[0]; vm.ToggleCurrent(); Assert.True(vm.Current.IsSelected);
        vm.UndoCommand.Execute(null); Assert.False(vm.Current.IsSelected); Assert.Equal(0, vm.Current.SelectionOrder);
        vm.RedoCommand.Execute(null); Assert.True(vm.Current.IsSelected); Assert.Equal(1, vm.Current.SelectionOrder);
        await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task GalleryVirtualisesTenThousandPhotos()
    {
        using var folder = new TestFolder(); var database = folder.File("large.albumproject");
        await using (var store = new AlbumSelector.Services.ProjectStore(database))
        {
            await store.InitialiseAsync(); await store.AddSourceAsync(new("s", "Synthetic", folder.Path));
            await store.UpsertPhotosAsync(Enumerable.Range(0, 10000).Select(i => new AlbumSelector.Core.Photo { SourceId = "s", Path = folder.File($"{i}.jpg"), RelativePath = $"IMG{i}.jpg", ModifiedUtc = DateTime.UtcNow }));
        }
        var window = new MainWindow(); await window.ViewModel.OpenProjectAsync(database); window.Show(); window.UpdateLayout();
        Assert.Equal(10000, window.ViewModel.Visible.Count);
        int realised = window.GetVisualDescendants().OfType<PhotoTile>().Count(); Assert.InRange(realised, 1, 150);
        await CloseAsync(window);
    }

    [AvaloniaFact]
    public async Task RendersSyntheticGalleryForVisualReview()
    {
        using var folder = new TestFolder(); for (int i = 0; i < 12; i++) folder.Image($"Family/IMG{i + 1}.jpg", new SkiaSharp.SKColor((byte)(40 + 10 * i), 90, 120));
        var window = new MainWindow(); await window.ViewModel.OpenProjectAsync(folder.File("render.albumproject")); await window.ViewModel.AddFolderAsync(folder.Path);
        window.ViewModel.Current = window.ViewModel.Visible[0]; window.ViewModel.Current.IsSelected = true; window.Show(); window.UpdateLayout();
        await Task.Delay(300, TestContext.Current.CancellationToken);
        window.UpdateLayout();
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        Assert.NotNull(root); Directory.CreateDirectory(Path.Combine(root.FullName, "artifacts"));
        using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1440, 900), new Vector(96, 96));
        bitmap.Render(window); bitmap.Save(Path.Combine(root.FullName, "artifacts", "UI-SNAPSHOT.png"));
        await CloseAsync(window);
    }
}
