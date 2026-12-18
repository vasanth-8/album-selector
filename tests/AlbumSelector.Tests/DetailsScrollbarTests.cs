using AlbumSelector.App;
using AlbumSelector.ExportUI;
using AlbumSelector.Mobile;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public class DetailsScrollbarTests
{
    private static void CheckFields(Window window, ScrollViewer scroll)
    {
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Visible;
        window.UpdateLayout();
        var bar = Assert.Single(scroll.GetVisualDescendants().OfType<ScrollBar>(), b => b.Orientation == Orientation.Vertical && b.IsVisible);
        var point = bar.TranslatePoint(new Point(bar.Bounds.Width / 2, bar.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point); window.UpdateLayout();
        double left = bar.TranslatePoint(default, scroll)!.Value.X;
        var fields = scroll.GetVisualDescendants().Where(c => c is TextBox or ComboBox or NumericUpDown or Button or CheckBox)
            .Where(c => !c.GetVisualAncestors().TakeWhile(a => a != scroll).Any(a => a is ScrollBar));
        foreach (var field in fields)
        {
            double right = field.TranslatePoint(new Point(field.Bounds.Width, 0), scroll)!.Value.X;
            Assert.True(right <= left - 3, $"{field.GetType().Name} ends at {right}, scrollbar starts at {left}");
        }
        Assert.False(scroll.GetVisualDescendants().OfType<ScrollBar>().Any(b => b.Orientation == Orientation.Horizontal && b.IsVisible));
        scroll.Offset = new Vector(0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)); window.UpdateLayout();
    }

    [AvaloniaTheory]
    [InlineData(false, 1040, 640)]
    [InlineData(true, 1440, 900)]
    public async Task DesktopFieldsStayOutsideExpandedScrollbar(bool light, int width, int height)
    {
        using var files = new TestFolder(); files.Image();
        var window = new MainWindow { Width = width, Height = height, RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark };
        await window.ViewModel.OpenProjectAsync(files.File("test.albumproject")); await window.ViewModel.AddFolderAsync(files.Path);
        window.ViewModel.Current = window.ViewModel.All[0];
        try
        {
            window.Show(); CheckFields(window, window.FindControl<ScrollViewer>("PhotoDetailsScroll")!);
            CheckFields(window, window.FindControl<ScrollViewer>("SidebarScroll")!);
        }
        finally { var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.SetResult(); window.Close(); await closed.Task; }
    }

    [AvaloniaFact]
    public async Task MobileFieldsStayOutsideScrollbarOnNarrowScreen()
    {
        using var files = new TestFolder(); var image = files.Image(); await using var vm = new MobileWorkspace(files.File("workspace"));
        await vm.ImportAsync(new(AlbumSelector.Core.PhotoReferenceKind.ContentUri, "content://image", "photo.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default);
        vm.Current = vm.Photos[0];
        var view = new MobileView { DataContext = vm }; var window = new Window { Width = 360, Height = 760, Content = view };
        try { window.Show(); CheckFields(window, view.FindControl<ScrollViewer>("Details")!); }
        finally { window.Close(); }
    }
}
