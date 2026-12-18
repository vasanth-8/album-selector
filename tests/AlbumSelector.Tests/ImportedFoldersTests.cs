using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.ExportUI;
using AlbumSelector.Mobile;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Xunit;

namespace AlbumSelector.Tests;

public class ImportedFoldersTests
{
    [AvaloniaFact]
    public async Task DesktopButtonShowsFullLocationsAndCopiesChosenDriveLink()
    {
        using var files = new TestFolder(); files.Image("Wedding/a.jpg");
        var window = new MainWindow(); await window.ViewModel.OpenProjectAsync(files.File("project.albumproject"));
        await window.ViewModel.AddFolderAsync(Path.Combine(files.Path, "Wedding"));
        const string link = "https://drive.google.com/drive/folders/example?resourcekey=key";
        window.ViewModel.Sources.Add(new("drive", "Wedding Drive", link, "drive"));
        window.Show(); window.UpdateLayout();
        try
        {
            window.FindControl<Button>("ImportedFoldersButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var dialog = Assert.Single(window.OwnedWindows); dialog.UpdateLayout();
            var view = Assert.Single(dialog.GetVisualDescendants().OfType<ImportedFoldersView>());
            var picker = view.Children.OfType<ComboBox>().Single();
            var location = view.Children.OfType<TextBox>().Single();
            Assert.Equal(Path.Combine(files.Path, "Wedding"), location.Text); Assert.True(location.IsReadOnly);
            picker.SelectedIndex = 1; Assert.Equal(link, location.Text);
            view.Children.OfType<Button>().Single(b => b.Name == "CopyImportedSourceLocation").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var clipboard = dialog.Clipboard!;
            for (int i = 0; i < 50 && await clipboard.TryGetTextAsync() != link; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Equal(link, await clipboard.TryGetTextAsync());
            view.Children.OfType<Button>().Single(b => b.Name == "CloseImportedFolders").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        finally
        {
            foreach (var dialog in window.OwnedWindows.ToArray()) dialog.Close();
            var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close(); await closed.Task;
        }
    }

    [AvaloniaFact]
    public void NarrowViewAndEmptyImportsRemainReadable()
    {
        var path = "/very/long/original/folder/location/that/must/remain/fully/available/Wedding";
        var view = new ImportedFoldersView([new("one", "Wedding", path)]);
        var window = new Window { Width = 360, Height = 600, Content = new ScrollViewer { Content = view } }; window.Show(); window.UpdateLayout();
        try { Assert.Equal(path, view.Children.OfType<TextBox>().Single().Text); Assert.True(view.Bounds.Width <= 360); }
        finally { window.Close(); }
        var empty = new ImportedFoldersView([]);
        Assert.False(empty.Children.OfType<Button>().Single().IsEnabled);
    }

    [AvaloniaFact]
    public async Task MobileImportedSourceLocationsSurviveProjectReopen()
    {
        using var files = new TestFolder(); var image = files.Image(); var directory = files.File("workspace");
        var source = new PhotoSource("folder", "Wedding", "content://provider/tree/Wedding", "mobile-folder");
        await using (var vm = new MobileWorkspace(directory))
        {
            await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://photo/one", "a.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), TestContext.Current.CancellationToken, source, "a.jpg");
            Assert.Equal(source, Assert.Single(await vm.ReadImportedSourcesAsync()));
        }
        await using var reopened = new MobileWorkspace(directory);
        Assert.Equal(source, Assert.Single(await reopened.ReadImportedSourcesAsync()));
    }
}
