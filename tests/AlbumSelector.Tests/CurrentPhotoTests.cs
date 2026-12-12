using AlbumSelector.App;
using AlbumSelector.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class CurrentPhotoTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CurrentPhotoHasItsOwnHighlightIndependentOfKeepAndKeyboardFocus(bool dark)
    {
        using var folder = new TestFolder(); for (int i = 0; i < 8; i++) folder.Image($"IMG{i}.jpg");
        var window = new MainWindow { RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light }; var vm = window.ViewModel; await vm.OpenProjectAsync(folder.File("focus.albumproject")); await vm.AddFolderAsync(folder.Path);
        window.Show(); window.UpdateLayout(); vm.Visible[0].IsSelected = true;
        var tile = window.GetVisualDescendants().OfType<PhotoTile>().Single(t => ReferenceEquals(t.DataContext, vm.Visible[2]));
        var image = tile.GetVisualDescendants().OfType<Image>().Single();
        var point = image.TranslatePoint(new Point(image.Bounds.Width / 2, image.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
        await Task.Delay(50, TestContext.Current.CancellationToken); window.UpdateLayout();
        Assert.Same(vm.Visible[2], vm.Current); Assert.False(vm.Current.IsSelected);
        Assert.Same(tile, Assert.Single(window.GetVisualDescendants().OfType<PhotoTile>(), t => t.IsCurrentPhoto));
        var frame = tile.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "CurrentPhotoFrame");
        Assert.Equal(Color.Parse("#6AAFFF"), Assert.IsAssignableFrom<ISolidColorBrush>(frame.BorderBrush).Color);
        window.FindControl<TextBox>("SearchBox")!.Focus(); Assert.True(tile.IsCurrentPhoto);
        var other = window.GetVisualDescendants().OfType<PhotoTile>().Single(t => ReferenceEquals(t.DataContext, vm.Visible[1]));
        var keep = other.GetVisualDescendants().OfType<CheckBox>().Single();
        point = keep.TranslatePoint(new Point(keep.Bounds.Width / 2, keep.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
        await Task.Delay(40, TestContext.Current.CancellationToken); Assert.Same(vm.Visible[1], vm.Current); Assert.True(vm.Current.IsSelected);
        Assert.True(other.IsCurrentPhoto); Assert.False(tile.IsCurrentPhoto);
        await vm.FlushAsync(); await Close(window);
    }

    [AvaloniaFact]
    public async Task KeyboardNavigationAndReturningFromPreviewBringCurrentTileIntoView()
    {
        using var folder = new TestFolder(); for (int i = 0; i < 120; i++) folder.Image($"IMG{i:D3}.jpg");
        var window = new MainWindow { Width = 1040, Height = 640, RequestedThemeVariant = ThemeVariant.Dark }; var vm = window.ViewModel;
        await vm.OpenProjectAsync(folder.File("scroll.albumproject")); await vm.AddFolderAsync(folder.Path); window.Show(); window.UpdateLayout();
        vm.Current = vm.Visible[0]; var gallery = window.FindControl<ListBox>("Gallery")!; gallery.Focus();
        for (int i = 0; i < 15; i++) { window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None); window.KeyReleaseQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None); }
        await Task.Delay(100, TestContext.Current.CancellationToken); window.UpdateLayout();
        Assert.Same(vm.Visible[60], vm.Current); AssertVisibleCurrent(window);
        window.OpenViewer(); var viewer = Assert.Single(window.OwnedWindows.OfType<ViewerWindow>());
        vm.Current = vm.Visible[^1]; viewer.Close(); await Task.Delay(100, TestContext.Current.CancellationToken); window.UpdateLayout();
        Assert.Same(vm.Visible[^1], vm.Current); AssertVisibleCurrent(window);
        Assert.InRange(window.GetVisualDescendants().OfType<PhotoTile>().Count(), 1, 100);
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        using var render = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1040, 640), new Vector(96, 96)); render.Render(window);
        render.Save(Path.Combine(root!.FullName, "artifacts", "CURRENT-PHOTO-FOCUS.png"));
        await Close(window);
    }

    private static void AssertVisibleCurrent(MainWindow window)
    {
        var gallery = window.FindControl<ListBox>("Gallery")!;
        var tile = Assert.Single(gallery.GetVisualDescendants().OfType<PhotoTile>(), t => t.IsCurrentPhoto);
        Assert.Same(window.ViewModel.Current, tile.DataContext);
        var point = tile.TranslatePoint(default, gallery)!.Value;
        Assert.InRange(point.Y, -1, gallery.Bounds.Height);
        Assert.True(point.Y + tile.Bounds.Height <= gallery.Bounds.Height + 1);
    }

    [AvaloniaFact]
    public async Task SettingsUsesPlainNameAndLoadsTechnicalInformationOnlyWhenExpanded()
    {
        var window = new MainWindow(); window.Show();
        var button = window.FindControl<Button>("SettingsButton")!; Assert.Equal("Settings", button.Content);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var settings = Assert.Single(window.OwnedWindows); Assert.Equal("Settings", settings.Title);
        var technical = settings.GetLogicalDescendants().OfType<Expander>().Single(e => e.Name == "TechnicalInformation");
        Assert.False(technical.IsExpanded); Assert.Null(technical.Content);
        technical.IsExpanded = true; Assert.NotEmpty(Assert.IsType<TextBlock>(technical.Content).Text!);
        Assert.DoesNotContain(settings.GetLogicalDescendants().OfType<TextBlock>(), text => text.Text == "Settings & diagnostics");
        settings.Close(); await Close(window);
    }

    private static async Task Close(MainWindow window)
    {
        var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
}
