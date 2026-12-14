using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class ViewerInteractionTests
{
    [AvaloniaFact]
    public async Task WheelKeepsCursorAnchorAndDraggingPansImageAndFilmstrip()
    {
        using var folder = new TestFolder(); var original = folder.Image(); string project = folder.File("interaction.albumproject");
        await using (var store = new ProjectStore(project))
        {
            await store.InitialiseAsync(); await store.AddSourceAsync(new("s", "Photos", folder.Path));
            await store.UpsertPhotosAsync(Enumerable.Range(0, 100).Select(i => new Photo { SourceId = "s", Path = original.Path, RelativePath = $"IMG{i:D3}.jpg", Size = original.Size, ModifiedUtc = original.ModifiedUtc }));
        }
        var vm = new MainViewModel(); ViewerWindow? viewer = null;
        try
        {
            await vm.OpenProjectAsync(project); vm.Current = vm.Visible[0];
            for (int i = 0; vm.Preview is null && i < 100; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            viewer = new ViewerWindow(vm); viewer.Show(); viewer.UpdateLayout();
            var scroll = viewer.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "PhotoScroll");
            var image = viewer.GetVisualDescendants().OfType<Image>().Single(i => i.Name == "PreviewImage");
            var cursor = scroll.TranslatePoint(new Point(scroll.Bounds.Width * .7, scroll.Bounds.Height * .65), viewer)!.Value;
            var before = viewer.TranslatePoint(cursor, image)!.Value;
            double x = before.X / image.Bounds.Width, y = before.Y / image.Bounds.Height;
            viewer.MouseWheel(cursor, new Vector(0, 4)); viewer.UpdateLayout();
            var after = viewer.TranslatePoint(cursor, image)!.Value;
            Assert.InRange(Math.Abs(after.X / image.Bounds.Width - x), 0, .01);
            Assert.InRange(Math.Abs(after.Y / image.Bounds.Height - y), 0, .01);
            var offset = scroll.Offset;
            viewer.MouseDown(cursor, MouseButton.Left); viewer.MouseMove(cursor - new Vector(40, 30)); viewer.MouseUp(cursor - new Vector(40, 30), MouseButton.Left); viewer.UpdateLayout();
            Assert.True(scroll.Offset.X > offset.X + 20); Assert.True(scroll.Offset.Y > offset.Y + 10);
            var strip = viewer.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "PreviewFilmstrip");
            var stripScroll = strip.GetVisualDescendants().OfType<ScrollViewer>().Single();
            var stripPoint = strip.TranslatePoint(new Point(strip.Bounds.Width * .7, 40), viewer)!.Value;
            double old = stripScroll.Offset.X; var current = vm.Current;
            viewer.MouseWheel(stripPoint, new Vector(0, -3)); viewer.UpdateLayout(); Assert.True(stripScroll.Offset.X > old);
            old = stripScroll.Offset.X;
            viewer.MouseDown(stripPoint, MouseButton.Left); viewer.MouseMove(stripPoint - new Vector(90, 0)); viewer.MouseUp(stripPoint - new Vector(90, 0), MouseButton.Left); viewer.UpdateLayout();
            Assert.True(stripScroll.Offset.X > old + 40); Assert.Same(current, vm.Current);
            old = stripScroll.Offset.X; await vm.PersistAnalysisAsync(); viewer.UpdateLayout();
            Assert.InRange(Math.Abs(stripScroll.Offset.X - old), 0, 1);
            Assert.InRange(strip.GetVisualDescendants().OfType<FilmstripTile>().Count(), 1, 30);
        }
        finally { viewer?.Close(); await vm.DisposeAsync(); }
    }
}
