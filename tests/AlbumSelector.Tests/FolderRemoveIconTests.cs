using AlbumSelector.App;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Media.Imaging;
using Xunit;

namespace AlbumSelector.Tests;

public class FolderRemoveIconTests
{
    [AvaloniaTheory]
    [InlineData(false, 205)]
    [InlineData(true, 330)]
    public async Task FolderCrossIsCenteredClearOfLabelsAndScrollbarAndTargetsClickedFolder(bool light, int sidebarWidth)
    {
        using var files = new TestFolder(); files.Image("Wedding/Traditional photographs with a long folder name/a.jpg"); files.Image("Wedding/Candid/b.jpg"); files.Image("Reception/c.jpg");
        var window = new MainWindow { Width = 1240, Height = 760, RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark };
        var vm = window.ViewModel; await vm.OpenProjectAsync(files.File("project.albumproject")); await vm.AddFolderAsync(files.Path);
        try
        {
            var sidebar = window.FindControl<Border>("Sidebar")!;
            ((Grid)sidebar.Parent!).ColumnDefinitions[0].Width = new GridLength(sidebarWidth);
            window.Show(); window.UpdateLayout();
            var list = window.FindControl<ListBox>("SourceFolders")!; var scroll = window.FindControl<ScrollViewer>("SidebarScroll")!;
            var bar = scroll.GetVisualDescendants().OfType<ScrollBar>().Single(b => b.Orientation == Orientation.Vertical && b.IsVisible);
            foreach (var folder in vm.Folders.ToArray())
            {
                list.ScrollIntoView(folder); window.UpdateLayout();
                var item = list.GetVisualDescendants().OfType<ListBoxItem>().Single(i => ReferenceEquals(i.DataContext, folder)); item.BringIntoView(); window.UpdateLayout();
                var cross = item.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("folderRemove"));
                var point = cross.TranslatePoint(new Point(14, 14), window)!.Value;
                window.MouseMove(point); window.UpdateLayout(); Assert.Equal(1, cross.Opacity);
                var icon = Assert.IsType<Avalonia.Controls.Shapes.Path>(cross.Content);
                Assert.NotNull(icon.Stroke); Assert.Equal(cross.Foreground, icon.Stroke);
                var center = icon.TranslatePoint(new Point(icon.Bounds.Width / 2, icon.Bounds.Height / 2), cross)!.Value;
                Assert.InRange(center.X, 13, 15); Assert.InRange(center.Y, 13, 15);
                var row = Assert.IsType<Grid>(cross.Parent); var label = row.Children.OfType<TextBlock>().Single();
                var tip = Assert.IsType<string>(ToolTip.GetTip(label));
                Assert.Equal(folder.FullName, tip); Assert.False(string.IsNullOrWhiteSpace(tip));
                Assert.True(label.Bounds.Right <= cross.Bounds.Left - 3);
                var rowCenter = icon.TranslatePoint(new Point(5, 5), row)!.Value;
                Assert.InRange(rowCenter.Y, row.Bounds.Height / 2 - 1, row.Bounds.Height / 2 + 1);
                double crossRight = cross.TranslatePoint(new Point(cross.Bounds.Width, 0), scroll)!.Value.X;
                Assert.True(crossRight <= bar.TranslatePoint(default, scroll)!.Value.X - 3);
                window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
                await Task.Delay(40, TestContext.Current.CancellationToken);
                Assert.Equal(folder.SourceId, vm.CurrentFolder?.SourceId); Assert.Equal(folder.RelativePath, vm.CurrentFolder?.RelativePath);
                var dialog = window.OwnedWindows.Single(w => w.Title == "Remove folder from project"); dialog.UpdateLayout();
                dialog.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Cancel")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(40, TestContext.Current.CancellationToken); Assert.Equal(3, vm.All.Count);
            }
            var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
            using var image = new RenderTargetBitmap(new PixelSize((int)sidebar.Bounds.Width, (int)sidebar.Bounds.Height), new Vector(96, 96));
            image.Render(sidebar); image.Save(Path.Combine(root!.FullName, "artifacts", light ? "FOLDER-X-LIGHT.png" : "FOLDER-X-DARK.png"));
        }
        finally
        {
            foreach (var dialog in window.OwnedWindows.ToArray()) dialog.Close();
            var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.SetResult(); window.Close(); await closed.Task;
        }
    }
}
