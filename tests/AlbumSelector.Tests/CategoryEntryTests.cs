using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.ExportUI;
using AlbumSelector.Mobile;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia;
using Avalonia.VisualTree;
using Avalonia.Controls.Templates;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;
using Xunit;

namespace AlbumSelector.Tests;

public class CategoryEntryTests
{
    private static async Task ClickSuggestion(CategoryEntry entry, string name, bool touch = false)
    {
        var box = entry.GetVisualDescendants().OfType<AutoCompleteBox>().Single(); Assert.True(box.IsDropDownOpen);
        var popup = box.GetTemplateChildren().OfType<Popup>().Single();
        var item = popup.Child!.GetVisualDescendants().OfType<ListBoxItem>().Single(i => Equals(i.DataContext, name) || Equals(i.Content, name));
        var root = TopLevel.GetTopLevel(item)!; root.UpdateLayout();
        var point = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), root)!.Value;
        if (touch) { using var contact = root.TouchBegin(point); root.TouchEnd(contact, point); }
        else { root.MouseDown(point, MouseButton.Left); root.MouseUp(point, MouseButton.Left); }
        await Task.Delay(100, TestContext.Current.CancellationToken);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChevronStaysCenteredInLightAndDarkThemes(bool light)
    {
        var entry = new CategoryEntry(); var window = new Window { Content = entry, Width = 360, Height = 200, RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark };
        try
        {
            window.Show(); window.UpdateLayout();
            var button = entry.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "BrowseCategories");
            var icon = Assert.IsType<Avalonia.Controls.Shapes.Path>(button.Content);
            var center = icon.TranslatePoint(new Point(icon.Bounds.Width / 2, icon.Bounds.Height / 2), button)!.Value;
            Assert.InRange(center.X, button.Bounds.Width / 2 - 1, button.Bounds.Width / 2 + 1);
            Assert.InRange(center.Y, button.Bounds.Height / 2 - 1, button.Bounds.Height / 2 + 1);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ClickingASuggestionReplacesSearchTextAndCommittedValue(bool bulk, bool touch)
    {
        var entry = new CategoryEntry { Text = "Family", CommitOnInput = bulk, Suggestions = new[] { "Reception", "Reception portraits", "Family" } };
        var window = new Window { Width = 380, Height = 360, Content = entry };
        try
        {
            window.Show(); window.UpdateLayout();
            var text = entry.GetVisualDescendants().OfType<TextBox>().Single();
            text.Focus(); text.SelectAll(); window.KeyTextInput("Rec");
            await Task.Delay(80, TestContext.Current.CancellationToken); window.UpdateLayout();
            var box = entry.GetVisualDescendants().OfType<AutoCompleteBox>().Single(); Assert.True(box.IsDropDownOpen);
            await ClickSuggestion(entry, "Reception portraits", touch);
            Assert.Equal("Reception portraits", text.Text); Assert.Equal("Reception portraits", entry.Text); Assert.False(box.IsDropDownOpen);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public async Task AddRemainsClickableWhileMatchingSuggestionsAreOpen()
    {
        var entry = new CategoryEntry { Suggestions = new[] { "Reception", "Reception portraits" } };
        var window = new Window { Width = 360, Height = 240, Content = entry };
        try
        {
            window.Show(); window.UpdateLayout(); var text = entry.GetVisualDescendants().OfType<TextBox>().Single();
            text.Focus(); window.KeyTextInput("Rec"); await Task.Delay(80, TestContext.Current.CancellationToken); window.UpdateLayout();
            var autocomplete = entry.GetVisualDescendants().OfType<AutoCompleteBox>().Single(); Assert.True(autocomplete.IsDropDownOpen);
            var add = entry.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "AddCategory"); Assert.True(add.IsVisible);
            var point = add.TranslatePoint(new Point(add.Bounds.Width / 2, add.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
            await Task.Delay(40, TestContext.Current.CancellationToken); Assert.Equal("Rec", entry.Text); Assert.False(autocomplete.IsDropDownOpen);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public async Task TypingOpensFilteredSuggestionsAndArrowShowsAllWithoutChangingTheText()
    {
        var entry = new CategoryEntry { Suggestions = new[] { "Reception", "Pre-wedding", "Family" } };
        var window = new Window { Content = entry, Width = 360, Height = 220 };
        try
        {
            window.Show(); window.UpdateLayout();
            var autocomplete = entry.GetVisualDescendants().OfType<AutoCompleteBox>().Single();
            var text = entry.GetVisualDescendants().OfType<TextBox>().Single();
            string[] shown = []; autocomplete.Populated += (_, e) => shown = e.Data.Cast<string>().ToArray();
            text.Focus(); window.KeyTextInput("RE");
            await Task.Delay(80, TestContext.Current.CancellationToken); window.UpdateLayout();
            Assert.True(autocomplete.IsDropDownOpen); Assert.Equal(new[] { "Reception", "Pre-wedding" }, shown);
            autocomplete.IsDropDownOpen = false;
            entry.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "BrowseCategories").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(40, TestContext.Current.CancellationToken);
            Assert.True(autocomplete.IsDropDownOpen); Assert.Equal(3, shown.Length); Assert.Equal("RE", autocomplete.Text); Assert.Null(entry.Text);
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null); window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null); window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            await Task.Delay(40, TestContext.Current.CancellationToken); Assert.Equal("Reception", entry.Text);
            autocomplete.IsDropDownOpen = false;
            text.Focus(); text.SelectAll(); window.KeyTextInput("New album category");
            await Task.Delay(40, TestContext.Current.CancellationToken);
            Assert.Equal("New album category", autocomplete.Text); Assert.Equal("Reception", entry.Text); Assert.False(autocomplete.IsDropDownOpen);
            var add = entry.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "AddCategory"); Assert.True(add.IsVisible);
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.Equal("New album category", entry.Text); Assert.False(add.IsVisible);
            text.Focus(); text.SelectAll(); window.KeyTextInput("Another new category"); await Task.Delay(40, TestContext.Current.CancellationToken);
            Assert.Equal("New album category", entry.Text);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null); window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            await Task.Delay(40, TestContext.Current.CancellationToken); Assert.Equal("Another new category", entry.Text);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public async Task DesktopPickerUsesCurrentProjectNamesAndAllowsTypingAndBulkAssignment()
    {
        using var files = new TestFolder(); files.Image("a.jpg"); files.Image("b.jpg");
        var window = new MainWindow(); var vm = window.ViewModel;
        await vm.OpenProjectAsync(files.File("first.albumproject")); await vm.AddFolderAsync(files.Path);
        try
        {
            vm.All[0].Category = "Reception"; vm.All[1].Category = "Family"; vm.Current = vm.All[1];
            window.Show(); window.UpdateLayout();
            var entry = window.FindControl<CategoryEntry>("PhotoCategoryEntry")!;
            var choices = entry.GetVisualDescendants().OfType<AutoCompleteBox>().Single();
            var editor = entry.GetVisualDescendants().OfType<TextBox>().Single();
            Assert.Contains("Reception", choices.ItemsSource!.Cast<string>());
            editor.Focus(); editor.SelectAll(); window.KeyTextInput("Rec"); await Task.Delay(80, TestContext.Current.CancellationToken); await ClickSuggestion(entry, "Reception"); Assert.Equal("Reception", vm.Current.Category);
            editor.Focus(); editor.SelectAll(); window.KeyTextInput("Family Favourites"); await Task.Delay(40, TestContext.Current.CancellationToken); Assert.Equal("Reception", vm.Current.Category);
            var current = vm.Current; vm.Current = vm.All[0]; await Task.Delay(40, TestContext.Current.CancellationToken);
            Assert.Equal("Reception", editor.Text); Assert.Equal("Reception", vm.Current.Category);
            vm.Current = current; editor.Focus(); editor.SelectAll(); window.KeyTextInput("Family Favourites"); await Task.Delay(40, TestContext.Current.CancellationToken);
            entry.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "AddCategory").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.Equal("Family Favourites", vm.Current.Category);
            Assert.Contains("Family Favourites", vm.Categories); Assert.Contains("type a new", entry.Hint);
            var bulk = window.FindControl<CategoryEntry>("BulkCategoryEntry")!;
            var bulkEditor = bulk.GetVisualDescendants().OfType<TextBox>().Single(); bulkEditor.Focus(); bulkEditor.SelectAll(); window.KeyTextInput("Fam"); await Task.Delay(80, TestContext.Current.CancellationToken); await ClickSuggestion(bulk, "Family Favourites");
            Assert.Equal("Family Favourites", vm.CategoryInput); Assert.Equal("Reception", vm.All[0].Category);
            vm.All[0].IsSelected = true; vm.ApplyCategoryCommand.Execute(null); Assert.Equal("Family Favourites", vm.All[0].Category);
            await vm.FlushAsync(); await vm.OpenProjectAsync(files.File("first.albumproject")); Assert.Contains("Family Favourites", vm.Categories);
            await vm.OpenProjectAsync(files.File("second.albumproject")); window.UpdateLayout(); Assert.Empty(choices.ItemsSource!);
        }
        finally { var done = new TaskCompletionSource(); window.Closed += (_, _) => done.SetResult(); window.Close(); await done.Task; }
    }

    [AvaloniaFact]
    public async Task MobilePickerBindsExistingAndNewNamesAndRestoresThemOnReopen()
    {
        using var files = new TestFolder(); var image = files.Image(); string directory = files.File("workspace");
        await using var vm = new MobileWorkspace(directory);
        await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://image", "photo.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(image.Path)), default);
        var other = files.Image("other.jpg", SkiaSharp.SKColors.Red);
        await vm.ImportAsync(new(PhotoReferenceKind.ContentUri, "content://other", "other.jpg"), _ => Task.FromResult<Stream>(File.OpenRead(other.Path)), default);
        vm.Photos[1].Category = "Wedding";
        vm.Current = vm.Photos[0]; vm.Current.Category = "Wedding"; await vm.SaveAsync(); vm.Refresh();
        var view = new MobileView { DataContext = vm }; var window = new Window { Content = view, Width = 360, Height = 760 };
        try
        {
            window.Show(); window.UpdateLayout();
            var entry = view.FindControl<CategoryEntry>("PhotoCategoryEntry")!;
            var editor = entry.GetVisualDescendants().OfType<TextBox>().Single(); var choices = entry.GetVisualDescendants().OfType<AutoCompleteBox>().Single();
            Assert.Contains("Wedding", choices.ItemsSource!.Cast<string>());
            entry.BringIntoView(); window.UpdateLayout(); Assert.True(editor.Focus()); editor.SelectAll(); window.KeyTextInput("Family");
            for (int i = 0; choices.Text != "Family" && i < 200; i++) await Task.Delay(5, TestContext.Current.CancellationToken);
            Assert.Equal("Family", choices.Text); Assert.Equal("Wedding", vm.Current.Category);
            entry.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "AddCategory").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.Equal("Family", vm.Current.Category); await vm.SaveAsync(); vm.Refresh();
            Assert.Contains("Family", choices.ItemsSource!.Cast<string>());
            await using (var saved = new MobileWorkspace(directory)) { await saved.InitializeAsync(); Assert.Contains("Family", saved.CategorySuggestions); }
            editor.Focus(); editor.SelectAll(); window.KeyTextInput("Wed"); await Task.Delay(80, TestContext.Current.CancellationToken); await ClickSuggestion(entry, "Wedding", true); Assert.Equal("Wedding", vm.Current.Category);
            await vm.SaveAsync(); Assert.Contains("type a new", entry.Hint);
        }
        finally { window.Close(); }
        await using var reopened = new MobileWorkspace(directory); await reopened.InitializeAsync(); Assert.Contains("Wedding", reopened.CategorySuggestions);
        await vm.NewProjectAsync(); Assert.Empty(vm.CategorySuggestions);
    }
}
