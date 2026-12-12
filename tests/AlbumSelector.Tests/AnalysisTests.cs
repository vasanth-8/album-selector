using AlbumSelector.Core;
using AlbumSelector.Services;
using SkiaSharp;
using Xunit;

namespace AlbumSelector.Tests;

public class AnalysisTests
{
    private static PhotoFeatures Features(string id, float[] embedding, string folder = "Scene") => new(
        new Photo { Id = id, SourceId = "s", RelativePath = folder + "/" + id + ".jpg", ModifiedUtc = new DateTime(2026, 1, 1) },
        0, new float[192], [new(SKRect.Create(20, 20), [], 1, embedding)], 100, 1);
    [Fact] public void SameSceneAndPeopleMatch() => Assert.True(BestShotService.Similar(Features("a", [1, 0]), Features("b", [1, 0])));
    [Fact] public void DifferentPeopleDoNotMatch() => Assert.False(BestShotService.Similar(Features("a", [1, 0]), Features("b", [0, 1])));
    [Fact] public void DifferentScenesDoNotMatch() => Assert.False(BestShotService.Similar(Features("a", [1, 0]), Features("b", [1, 0], "Other")));
    [Fact]
    public void DistinctMomentsDoNotMatch()
    { var a = Features("a", [1, 0]); var b = Features("b", [1, 0]); b.Photo.ModifiedUtc = b.Photo.ModifiedUtc.AddHours(1); Assert.False(BestShotService.Similar(a, b)); }
    [Fact]
    public void ScoresAreBoundedAndSharpnessHelps()
    { Assert.InRange(BestShotService.QualityScore(0, 0), 0, 100); Assert.InRange(BestShotService.QualityScore(100000, 1), 0, 100); Assert.True(BestShotService.QualityScore(1000, 1) > BestShotService.QualityScore(1, 1)); }
    [Fact]
    public void GroupsRecommendWithoutSelecting()
    { var a = Features("a", [1, 0]); var b = Features("b", [1, 0]); a.Photo.Quality = 40; b.Photo.Quality = 80; var group = Assert.Single(BestShotService.Group([a, b])); Assert.Equal(b.Photo, group.Recommendation); Assert.False(b.Photo.IsSelected); }
    [Fact]
    public void HardwareReportsRealCpuProvider()
    { var info = HardwareService.Detect(); Assert.True(info.LogicalProcessors > 0); Assert.Contains("CPUExecutionProvider", info.Providers); }

    [Fact]
    public async Task VerifiedModelsExecuteOnSyntheticImage()
    {
        using var folder = new TestFolder(); var p = folder.Image();
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        Assert.NotNull(root);
        var service = new BestShotService(Path.Combine(root.FullName, "models"));
        var groups = await service.AnalyseAsync([p], null, default);
        Assert.Empty(groups); Assert.NotNull(p.Quality); Assert.Contains("model-detected faces", p.AnalysisReason);
    }
}
