using AlbumSelector.App;
using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Xunit;

namespace AlbumSelector.Tests;

public class BestShotUiTests
{
    [AvaloniaFact]
    public void SettingsExposeFourModesAndValidateWeights()
    {
        var window = new BestShotSettingsWindow(new()); window.Show();
        var modes = window.FindControl<ComboBox>("AnalysisMode")!; Assert.Equal(4, modes.ItemCount); Assert.Equal(0, modes.SelectedIndex);
        modes.SelectedIndex = (int)AnalysisMode.ObjectAndScene;
        window.FindControl<Button>("StartAnalysis")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(AnalysisMode.ObjectAndScene, window.SelectedOptions!.Mode); Assert.True(window.SelectedOptions.Weights.Values.Sum() > 0);
    }
    [AvaloniaFact]
    public async Task StandaloneReviewSupportsComparisonKeepManualOverrideAndUndo()
    {
        using var folder = new TestFolder(); folder.Image("a.jpg"); folder.Image("b.jpg", SkiaSharp.SKColors.Red);
        var vm = new MainViewModel(new UserPreferences()); await vm.OpenProjectAsync(folder.File("review.albumproject")); await vm.AddFolderAsync(folder.Path);
        var analysis = await new BestShotService(folder.File("no-models")).AnalyseDetailedAsync(vm.All, new() { Mode = AnalysisMode.GeneralQuality }, ct: TestContext.Current.CancellationToken);
        var window = new BestShotWindow(vm, analysis); window.Show(); window.UpdateLayout();
        Assert.Equal(2, window.FindControl<ListBox>("AnalysisItems")!.ItemCount);
        Assert.NotNull(window.FindControl<ComboBox>("LeftCandidate")!.SelectedItem);
        Assert.NotNull(window.FindControl<ComboBox>("RightCandidate")!.SelectedItem);
        var first = (Photo)window.FindControl<ComboBox>("LeftCandidate")!.SelectedItem!;
        window.FindControl<Button>("KeepLeft")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.True(first.IsSelected);
        window.ChooseManual(first); Assert.True(first.BestShotOverride); Assert.False(first.IsRejected);
        vm.UndoCommand.Execute(null); Assert.False(first.BestShotOverride); Assert.True(first.IsSelected);
        window.ChooseManual(first); await vm.FlushAsync(); window.Close();
        await vm.OpenProjectAsync(folder.File("review.albumproject")); Assert.True(Assert.Single(vm.All, p => p.Id == first.Id).BestShotOverride);
        await vm.DisposeAsync();
    }
    [AvaloniaFact]
    public async Task GroupReviewRanksAndAllowsAnAlternativeWithoutClearingManualSelections()
    {
        using var folder = new TestFolder(); folder.Image("a.jpg"); folder.Image("b.jpg"); var vm = new MainViewModel(new UserPreferences());
        await vm.OpenProjectAsync(folder.File("group.albumproject")); await vm.AddFolderAsync(folder.Path);
        var general = await new BestShotService(folder.File("no-models")).AnalyseDetailedAsync(vm.All, new() { Mode = AnalysisMode.GeneralQuality }, ct: TestContext.Current.CancellationToken);
        var a = vm.All[0]; var b = vm.All[1]; a.IsSelected = true; a.Quality = 90; b.Quality = 60;
        var group = new BestShotGroup("g", [a, b], a, "Test ranking");
        var analysis = general with { Groups = [group], Standalone = [] };
        var window = new BestShotWindow(vm, analysis); window.Show(); window.UpdateLayout(); window.ChooseManual(b);
        Assert.True(a.IsSelected); Assert.True(b.BestShotOverride); Assert.False(a.BestShotOverride); Assert.False(b.IsRejected); window.Close(); await vm.DisposeAsync();
    }
    [AvaloniaFact]
    public async Task RenderRealPhotographComparison()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        using var folder = new TestFolder();
        foreach (var file in new[] { "astronaut.png", "chelsea.png", "coffee.png" }) File.Copy(Path.Combine(root!.FullName, "tests", "AlbumSelector.Tests", "Fixtures", file), folder.File(file));
        var vm = new MainViewModel(new UserPreferences()); await vm.OpenProjectAsync(folder.File("comparison.albumproject")); await vm.AddFolderAsync(folder.Path);
        var analysis = await new BestShotService(Path.Combine(root!.FullName, "models")).AnalyseDetailedAsync(vm.All, new() { Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
        var window = new BestShotWindow(vm, analysis); window.Show(); window.UpdateLayout(); await Task.Delay(400, TestContext.Current.CancellationToken); window.UpdateLayout();
        using var render = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1250, 860), new Vector(96, 96)); render.Render(window);
        Directory.CreateDirectory(Path.Combine(root.FullName, "artifacts")); render.Save(Path.Combine(root.FullName, "artifacts", "BEST_SHOT_REVIEW.png"));
        Assert.Empty(analysis.Failures); window.Close(); await vm.DisposeAsync();
    }
}
