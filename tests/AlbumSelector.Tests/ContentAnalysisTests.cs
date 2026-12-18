using AlbumSelector.Core;
using AlbumSelector.Services;
using Microsoft.Data.Sqlite;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;
using Xunit;

namespace AlbumSelector.Tests;

public class ContentAnalysisTests
{
    private static string Root
    {
        get { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "global.json"))) d = d.Parent; return d!.FullName; }
    }
    private static string Fixture(string name) => Path.Combine(Root, "tests", "AlbumSelector.Tests", "Fixtures", name);
    private static Photo PhotoFor(string file, string? id = null) => new() { Id = id ?? Guid.NewGuid().ToString("N"), SourceId = "test", Path = file, RelativePath = "Session/" + Path.GetFileName(file), Size = new FileInfo(file).Length, ModifiedUtc = new DateTime(2026, 1, 1) };
    private static PhotoFeatures Subject(string id, string label = "salient subject", float[]? appearance = null) => new(
        new Photo { Id = id, SourceId = "test", RelativePath = "Scene/" + id + ".jpg", ModifiedUtc = new DateTime(2026, 1, 1) },
        0, new float[192], [], 100, 1)
    {
        SceneEmbedding = [1, 0],
        Subjects = [new(label, SKRect.Create(40, 40), [1, 0], appearance ?? new float[16], 0)],
        Content = new(ContentKind.Objects, HumanPresence.NoHumanEvidence, 0, 0, [label], "test evidence")
    };

    [Fact]
    public void MissingFaceMetricsRedistributeWeightsWithoutPenalty()
    {
        MetricValue[] general = [new(QualityMetric.Sharpness, .8, "measured"), new(QualityMetric.Exposure, .8, "measured"), new(QualityMetric.FaceSharpness, null, "no face")];
        var weights = new Dictionary<QualityMetric, double> { [QualityMetric.Sharpness] = 10, [QualityMetric.Exposure] = 10, [QualityMetric.FaceSharpness] = 80 };
        var result = QualityScoring.Calculate(general, weights); Assert.Equal(80, result.Score!.Value, 6);
        Assert.Equal(100, result.AppliedWeights.Values.Sum(), 6); Assert.DoesNotContain(QualityMetric.FaceSharpness, result.AppliedWeights.Keys);
        var human = QualityScoring.Calculate(general.Select(m => m.Metric == QualityMetric.FaceSharpness ? m with { Value = .8 } : m), weights);
        Assert.Equal(result.Score, human.Score);
    }
    [Fact]
    public void UnavailableOrNonfiniteMetricsAreNotZeroScores()
    {
        var weights = new Dictionary<QualityMetric, double> { [QualityMetric.FaceSharpness] = 1, [QualityMetric.Sharpness] = 1 };
        Assert.Null(QualityScoring.Calculate([new(QualityMetric.FaceSharpness, null, "missing")], weights).Score);
        var score = QualityScoring.Calculate([new(QualityMetric.FaceSharpness, double.NaN, "invalid"), new(QualityMetric.Sharpness, .75, "valid")], weights);
        Assert.Equal(75, score.Score); Assert.Single(score.AppliedWeights);
    }
    [Fact]
    public void ConfiguredWeightsActuallyChangeRanking()
    {
        MetricValue[] a = [new(QualityMetric.Sharpness, 1, "sharp"), new(QualityMetric.Exposure, .2, "clipped")];
        MetricValue[] b = [new(QualityMetric.Sharpness, .3, "soft"), new(QualityMetric.Exposure, 1, "exposed")];
        var weights = new Dictionary<QualityMetric, double> { [QualityMetric.Sharpness] = 90, [QualityMetric.Exposure] = 10 };
        Assert.True(QualityScoring.Calculate(a, weights).Score > QualityScoring.Calculate(b, weights).Score);
        weights[QualityMetric.Sharpness] = 10; weights[QualityMetric.Exposure] = 90;
        Assert.True(QualityScoring.Calculate(a, weights).Score < QualityScoring.Calculate(b, weights).Score);
    }
    [Fact] public void ObjectsGroupWithoutFaces() => Assert.True(BestShotService.Similar(Subject("a"), Subject("b")));
    [Fact] public void SameBackgroundDifferentSubjectsDoNotGroup() => Assert.False(BestShotService.Similar(Subject("a", appearance: new float[16]), Subject("b", appearance: Enumerable.Repeat(1f, 16).ToArray())));
    [Fact] public void DifferentObjectLabelsDoNotGroup() => Assert.False(BestShotService.Similar(Subject("a", "cat"), Subject("b", "cup")));
    [Fact]
    public void MissingFaceDoesNotBlockSameHumanSubject()
    {
        var a = Subject("a", "person") with { Faces = [new(SKRect.Create(20, 20), [], 1, [1, 0])], Content = new(ContentKind.Portrait, HumanPresence.FacesDetected, 1, 1, [], "face") };
        var b = Subject("b", "person") with { Content = new(ContentKind.Portrait, HumanPresence.PeopleWithoutDetectedFaces, 1, 0, [], "body") };
        Assert.True(BestShotService.Similar(a, b));
    }
    [Theory]
    [InlineData(1, ContentKind.Portrait)]
    [InlineData(2, ContentKind.Couple)]
    [InlineData(5, ContentKind.Group)]
    public void HumanContentUsesAllPeople(int count, ContentKind kind)
    {
        var detections = Enumerable.Range(0, count).Select(_ => new DetectedSubject(0, "person", SKRect.Create(20, 40), .9f)).ToArray();
        var result = ContentFeatures.Classify(detections, count, null); Assert.Equal(kind, result.Kind); Assert.Equal(count, result.People);
    }
    [Fact]
    public void BodyDetectionDistinguishesMissedFacesFromNonHumanEvidence()
    {
        var body = ContentFeatures.Classify([new(0, "person", SKRect.Create(20, 40), .9f)], 0, null);
        var animal = ContentFeatures.Classify([new(15, "cat", SKRect.Create(20, 40), .9f)], 0, null);
        var unknown = ContentFeatures.Classify([], 0, null);
        Assert.Equal(HumanPresence.PeopleWithoutDetectedFaces, body.Humans); Assert.Equal(HumanPresence.NoHumanEvidence, animal.Humans); Assert.Equal(HumanPresence.Unknown, unknown.Humans);
    }
    [Fact]
    public void MixedContentRetainsHumanAndObjectEvidence()
    {
        var result = ContentFeatures.Classify([new(0, "person", SKRect.Create(20, 40), .9f), new(15, "cat", SKRect.Create(10, 20), .9f)], 1, null);
        Assert.Equal(ContentKind.Mixed, result.Kind); Assert.Contains("cat", result.Labels); Assert.Equal(HumanPresence.FacesDetected, result.Humans);
    }
    [Theory]
    [InlineData("necklace", 679, ContentKind.Jewellery)]
    [InlineData("daisy", 985, ContentKind.Flowers)]
    [InlineData("chandelier", 506, ContentKind.Decorations)]
    [InlineData("palace", 698, ContentKind.Architecture)]
    [InlineData("mountain", 970, ContentKind.Landscape)]
    [InlineData("pizza", 963, ContentKind.Food)]
    [InlineData("laptop", 620, ContentKind.Objects)]
    [InlineData("Labrador retriever", 208, ContentKind.Animals)]
    public void ContentFamiliesAreMapped(string label, int id, ContentKind kind) => Assert.Equal(kind, ContentFeatures.SemanticKind(label, id));

    [Theory]
    [InlineData("astronaut.png", true)]
    [InlineData("chelsea.png", false)]
    [InlineData("coffee.png", false)]
    public async Task ActualModelsAssessPhotographsAndPreserveUniqueSelections(string fixture, bool human)
    {
        var p = PhotoFor(Fixture(fixture)); p.IsSelected = true;
        var result = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync([p], new() { Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
        Assert.Empty(result.Failures); var assessed = Assert.Single(result.Assessments); Assert.NotNull(assessed.Quality.Score);
        Assert.Equal(100, assessed.Quality.AppliedWeights.Values.Sum(), 6); Assert.Single(result.Standalone); Assert.Empty(result.Groups);
        Assert.True(p.IsSelected); Assert.False(p.IsRejected); Assert.Contains("CPUExecutionProvider", assessed.Provider);
        if (human) Assert.Equal(HumanPresence.FacesDetected, assessed.Content.Humans);
        else { Assert.NotEqual(HumanPresence.FacesDetected, assessed.Content.Humans); Assert.DoesNotContain(QualityMetric.FaceSharpness, assessed.Quality.AppliedWeights.Keys); }
        if (fixture == "chelsea.png") Assert.Equal(ContentKind.Animals, assessed.Content.Kind);
        if (fixture == "coffee.png") Assert.Equal(ContentKind.Food, assessed.Content.Kind);
        Assert.Contains("version", p.AnalysisJson);
    }
    [Theory]
    [InlineData("astronaut.png")]
    [InlineData("chelsea.png")]
    [InlineData("coffee.png")]
    public async Task OneAnalysisGroupsIdenticalOriginalsAcrossSourcesAndMoments(string fixture)
    {
        var first = PhotoFor(Fixture(fixture)); first.SourceId = "first";
        var copy = PhotoFor(Fixture(fixture)); copy.SourceId = "second";
        copy.ModifiedUtc = first.ModifiedUtc.AddYears(1); copy.IsSelected = true;
        copy.BestShotOverride = true;
        var result = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync([first, copy],
            new() { Hardware = InferencePreference.CpuOnly, CandidateLimit = 1 }, ct: TestContext.Current.CancellationToken);
        Assert.Empty(result.Failures); var group = Assert.Single(result.Groups); Assert.Empty(result.Standalone);
        Assert.Equal(2, group.Photos.Count); Assert.Same(copy, group.Recommendation);
        Assert.Equal(first.DuplicateGroup, copy.DuplicateGroup); Assert.NotNull(first.ContentHash);
        Assert.Equal(first.SimilarGroup, copy.SimilarGroup);
        Assert.Equal(copy.Id, Assert.Single(ThumbnailStatus.Calculate([first, copy]).BestChoices));
        Assert.True(copy.IsSelected); Assert.False(first.IsSelected); Assert.False(first.IsRejected);
        copy.BestShotOverride = false;
        Assert.Equal(ThumbnailStatus.Preferred([first, copy]).Id, Assert.Single(ThumbnailStatus.Calculate([copy, first]).BestChoices));
    }

    [Fact]
    public async Task DriveBestChoiceHashesStagedOriginalWithoutDownloadingTwice()
    {
        var first = PhotoFor(Fixture("chelsea.png")); first.DriveId = "first"; first.Path = "drive:first";
        var copy = PhotoFor(Fixture("chelsea.png")); copy.DriveId = "copy"; copy.Path = "drive:copy";
        var remote = new CountingOriginalSource(Fixture("chelsea.png"));
        var result = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync([first, copy],
            new() { Mode = AnalysisMode.ObjectAndScene, Hardware = InferencePreference.CpuOnly },
            ct: TestContext.Current.CancellationToken, remote: remote);
        Assert.Empty(result.Failures); Assert.Single(result.Groups); Assert.Equal(2, remote.Downloads);
        Assert.Equal("drive:first", first.Path); Assert.Equal("drive:copy", copy.Path);
        Assert.NotNull(first.ContentHash); Assert.Equal(first.ContentHash, copy.ContentHash);
    }

    private sealed class CountingOriginalSource(string file) : IPhotoSource
    {
        public int Downloads { get; private set; }
        public IAsyncEnumerable<Photo> ScanAsync(PhotoSource source, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Stream> OpenOriginalAsync(Photo photo, CancellationToken cancellationToken = default)
        { Downloads++; return Task.FromResult<Stream>(File.OpenRead(file)); }
    }

    [Fact]
    public void IdenticalCopiesSurviveExpiredFeatureAnchorsWithoutGroupingUnrelatedSubjects()
    {
        var features = Enumerable.Range(0, 5).Select(i => Subject(i.ToString(), label: "subject" + i)).ToArray();
        features[0].Photo.DuplicateGroup = features[4].Photo.DuplicateGroup = "verified-original-bytes";
        features[0].Photo.Quality = features[4].Photo.Quality = 75;
        var group = Assert.Single(BestShotService.Group(features, options: new() { CandidateLimit = 1 }));
        Assert.Equal(2, group.Photos.Count); Assert.Contains(features[0].Photo, group.Photos); Assert.Contains(features[4].Photo, group.Photos);
        Assert.Contains("no quality advantage", group.Reason);
        Assert.Single(ThumbnailStatus.Calculate(features.Select(f => f.Photo)).BestChoices);
    }

    [Fact]
    public void ExactCopiesBridgeAnalysedGroupsAndLegacyMetadataWithoutMarkingUniquePhotos()
    {
        var a = new Photo { Id = "a", RelativePath = "a", DuplicateGroup = "bytes", SimilarGroup = "moment", Quality = 80 };
        var b = new Photo { Id = "b", RelativePath = "b", SimilarGroup = "moment", Quality = 90 };
        var c = new Photo { Id = "c", RelativePath = "c", DuplicateGroup = "bytes" };
        var unique = new Photo { Id = "unique", Quality = 100 };
        Assert.Equal("b", Assert.Single(ThumbnailStatus.Calculate([a, b, c, unique]).BestChoices));
        c.BestShotOverride = true;
        Assert.Equal("c", Assert.Single(ThumbnailStatus.Calculate([a, b, c, unique]).BestChoices));
        Assert.All(new[] { a, b, c, unique }, p => Assert.False(p.IsSelected));
    }

    [Fact]
    public async Task GeneralQualityWorksWithNoModelDirectoryAndScoresEveryUniquePhoto()
    {
        using var folder = new TestFolder(); var photos = new[] { folder.Image("a.jpg"), folder.Image("b.jpg", SKColors.Red) };
        var result = await new BestShotService(folder.File("missing-models")).AnalyseDetailedAsync(photos, new() { Mode = AnalysisMode.GeneralQuality }, ct: TestContext.Current.CancellationToken);
        Assert.Equal(2, result.Assessments.Count); Assert.Equal(2, result.Standalone.Count); Assert.Empty(result.Failures);
        Assert.All(result.Assessments, a => { Assert.NotNull(a.Quality.Score); Assert.Equal(HumanPresence.Unknown, a.Content.Humans); Assert.Contains("models not loaded", a.Provider); });
        Assert.All(photos, p => Assert.False(p.IsRejected));
    }
    [Theory]
    [InlineData(AnalysisMode.Automatic)]
    [InlineData(AnalysisMode.ObjectAndScene)]
    public async Task NonHumanGroupingDoesNotRequireAnyFaceModel(AnalysisMode mode)
    {
        using var folder = new TestFolder();
        foreach (var name in new[] { ContentModels.SemanticModel, ContentModels.ObjectModel, "imagenet-labels.txt" }) File.Copy(Path.Combine(Root, "models", name), folder.File(name));
        var photos = new[] { PhotoFor(Fixture("chelsea.png")), PhotoFor(Fixture("chelsea.png")) };
        var result = await new BestShotService(folder.Path).AnalyseDetailedAsync(photos, new() { Mode = mode, Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
        Assert.Empty(result.Failures); Assert.Single(result.Groups); Assert.All(result.Assessments, a => Assert.Equal(0, a.Content.Faces));
    }
    [Theory]
    [InlineData(AnalysisMode.Automatic)]
    [InlineData(AnalysisMode.HumanFocused)]
    [InlineData(AnalysisMode.ObjectAndScene)]
    [InlineData(AnalysisMode.GeneralQuality)]
    public async Task EveryModeScoresNonHumanPhotos(AnalysisMode mode)
    {
        var result = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync([PhotoFor(Fixture("coffee.png"))], new() { Mode = mode, Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
        Assert.Empty(result.Failures); Assert.NotNull(Assert.Single(result.Assessments).Quality.Score);
    }
    [Fact]
    public async Task ModelGroupingMatchesSameSubjectAndRejectsUnrelatedRealImages()
    {
        var first = PhotoFor(Fixture("chelsea.png"), "cat1"); var copy = PhotoFor(Fixture("chelsea.png"), "cat2"); var coffee = PhotoFor(Fixture("coffee.png"));
        var result = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync([first, copy, coffee], new() { Mode = AnalysisMode.ObjectAndScene, Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
        Assert.Empty(result.Failures); var group = Assert.Single(result.Groups); Assert.Equal(2, group.Photos.Count); Assert.DoesNotContain(coffee, group.Photos);
        Assert.Equal(coffee, Assert.Single(result.Standalone).Photo);
    }
    [Fact]
    public async Task ActualPersonDetectionRecognisesPhotographerWithObscuredFace()
    {
        using var folder = new TestFolder(); using var photo = SKBitmap.Decode(Fixture("camera.png"));
        using (var canvas = new SKCanvas(photo)) { using var paint = new SKPaint { Color = SKColors.Gray }; canvas.DrawRect(SKRect.Create(145, 60, 135, 145), paint); }
        using var image = SKImage.FromBitmap(photo); using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        string path = folder.File("occluded.png"); File.WriteAllBytes(path, data.ToArray());
        var result = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync([PhotoFor(path)], new() { Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
        Assert.Empty(result.Failures); var content = Assert.Single(result.Assessments).Content;
        Assert.Equal(HumanPresence.PeopleWithoutDetectedFaces, content.Humans); Assert.True(content.People > 0); Assert.Equal(0, content.Faces);
    }
    [Theory]
    [InlineData(2, ContentKind.Couple)]
    [InlineData(3, ContentKind.Group)]
    [InlineData(1, ContentKind.Mixed)]
    public async Task ActualModelsAssessCouplesGroupsAndMixedComposites(int count, ContentKind expected)
    {
        using var folder = new TestFolder(); using var human = SKBitmap.Decode(Fixture("astronaut.png")); using var cat = SKBitmap.Decode(Fixture("chelsea.png"));
        using var composite = new SKBitmap(512 * Math.Max(2, count), 512); using (var canvas = new SKCanvas(composite))
        {
            canvas.Clear(SKColors.LightGray);
            for (int i = 0; i < Math.Max(2, count); i++)
                if (expected == ContentKind.Mixed && i == 1) canvas.DrawBitmap(cat, SKRect.Create(i * 512, 0, 512, 512));
                else canvas.DrawBitmap(human, new SKRect(90, 0, 335, 300), SKRect.Create(i * 512, 0, 512, 512));
        }
        using var image = SKImage.FromBitmap(composite); using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        string path = folder.File("composite.png"); File.WriteAllBytes(path, encoded.ToArray());
        var result = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync([PhotoFor(path)], new() { Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
        Assert.Empty(result.Failures); Assert.Equal(expected, Assert.Single(result.Assessments).Content.Kind);
    }
    [Theory]
    [InlineData(ContentKind.Jewellery)]
    [InlineData(ContentKind.Food)]
    [InlineData(ContentKind.Decorations)]
    [InlineData(ContentKind.Flowers)]
    [InlineData(ContentKind.Architecture)]
    [InlineData(ContentKind.Landscape)]
    [InlineData(ContentKind.Objects)]
    public async Task FaceFreeGeneratedSubjectsCanBeScoredAndGrouped(ContentKind kind)
    {
        using var folder = new TestFolder(); using var bitmap = new SKBitmap(320, 240); using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.LightGray); using var paint = new SKPaint { Color = SKColors.DarkRed, IsAntialias = true };
            if (kind == ContentKind.Jewellery) { paint.Style = SKPaintStyle.Stroke; paint.StrokeWidth = 10; canvas.DrawCircle(160, 120, 55, paint); }
            else if (kind == ContentKind.Flowers) { for (int i = 0; i < 6; i++) canvas.DrawCircle(160 + 40 * MathF.Cos(i), 120 + 40 * MathF.Sin(i), 25, paint); }
            else if (kind is ContentKind.Architecture or ContentKind.Decorations) { for (int i = 0; i < 4; i++) canvas.DrawRect(SKRect.Create(60 + 50 * i, 60, 20, 130), paint); }
            else if (kind == ContentKind.Landscape) { using var path = new SKPath(); path.MoveTo(20, 200); path.LineTo(160, 30); path.LineTo(300, 200); path.Close(); canvas.DrawPath(path, paint); }
            else canvas.DrawOval(SKRect.Create(80, 60, 160, 120), paint);
        }
        using var image = SKImage.FromBitmap(bitmap); using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var firstPath = folder.File("a.png"); var secondPath = folder.File("b.png"); File.WriteAllBytes(firstPath, data.ToArray()); File.WriteAllBytes(secondPath, data.ToArray());
        var result = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync([PhotoFor(firstPath), PhotoFor(secondPath)], new() { Mode = AnalysisMode.ObjectAndScene, Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
        Assert.Empty(result.Failures); Assert.Equal(2, result.Assessments.Count); Assert.Single(result.Groups);
        Assert.All(result.Assessments, a => { Assert.NotNull(a.Quality.Score); Assert.DoesNotContain(QualityMetric.FaceSharpness, a.Quality.AppliedWeights.Keys); });
    }
    [Fact]
    public async Task VersionOneProjectMigratesWithoutLosingSelections()
    {
        using var folder = new TestFolder(); var database = folder.File("v1.albumproject"); var photo = folder.Image();
        await using (var store = new ProjectStore(database))
        {
            await store.InitialiseAsync(); await store.AddSourceAsync(new("local", "Test", folder.Path)); await store.UpsertPhotosAsync([photo]); photo.IsSelected = true; await store.SaveReviewAsync([photo]);
        }
        using (var old = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Pooling = false }.ToString()))
        {
            old.Open(); using var command = old.CreateCommand(); command.CommandText = "ALTER TABLE photos DROP COLUMN analysis; ALTER TABLE photos DROP COLUMN manual_best; PRAGMA user_version=1;"; command.ExecuteNonQuery();
        }
        await using var migrated = new ProjectStore(database); await migrated.InitialiseAsync(); var restored = Assert.Single(await migrated.ReadPhotosAsync());
        Assert.True(restored.IsSelected); Assert.Equal("", restored.AnalysisJson); Assert.False(restored.BestShotOverride);
    }
    [Fact]
    public void ManualRecommendationWinsWithoutChangingSelections()
    {
        var a = Subject("a"); var b = Subject("b"); a.Photo.Quality = 90; b.Photo.Quality = 50; b.Photo.BestShotOverride = true;
        var group = Assert.Single(BestShotService.Group([a, b])); Assert.Equal(b.Photo, group.Recommendation); Assert.False(b.Photo.IsSelected); Assert.False(a.Photo.IsRejected);
    }
    [Fact]
    public void GroupingDoesNotMergeThroughChainsOfWeakMatches()
    {
        var a = Subject("a"); var b = Subject("b") with { SceneEmbedding = [.8660254f, .5f] }; var c = Subject("c") with { SceneEmbedding = [.5f, .8660254f] };
        Assert.True(BestShotService.Similar(a, b)); Assert.True(BestShotService.Similar(b, c)); Assert.False(BestShotService.Similar(a, c));
        Assert.Equal(2, Assert.Single(BestShotService.Group([a, b, c])).Photos.Count); Assert.Null(c.Photo.SimilarGroup);
    }
    [Fact]
    public void CandidateWindowHasAnActualBound()
    {
        var a = Subject("a", "cat"); var b = Subject("b", "cup"); var c = Subject("c", "cat");
        Assert.Empty(BestShotService.Group([a, b, c], options: new() { CandidateLimit = 1 }));
    }
    [Fact]
    public async Task DifferentGeneratedObjectsOnSameBackgroundDoNotGroup()
    {
        using var folder = new TestFolder(); var photos = new List<Photo>();
        for (int i = 0; i < 2; i++)
        {
            using var bitmap = new SKBitmap(320, 240); using var canvas = new SKCanvas(bitmap); canvas.Clear(SKColors.LightGray);
            using var paint = new SKPaint { Color = i == 0 ? SKColors.Red : SKColors.Blue };
            if (i == 0) canvas.DrawCircle(160, 120, 45, paint); else canvas.DrawRect(SKRect.Create(100, 70, 120, 100), paint);
            using var image = SKImage.FromBitmap(bitmap); using var encoded = image.Encode(SKEncodedImageFormat.Png, 100); string file = folder.File($"subject{i}.png"); File.WriteAllBytes(file, encoded.ToArray()); photos.Add(PhotoFor(file));
        }
        var analysis = await new BestShotService(Path.Combine(Root, "models")).AnalyseDetailedAsync(photos, new() { Mode = AnalysisMode.ObjectAndScene, Hardware = InferencePreference.CpuOnly }, ct: TestContext.Current.CancellationToken);
        Assert.Empty(analysis.Failures); Assert.Empty(analysis.Groups); Assert.Equal(2, analysis.Standalone.Count);
    }
    [Fact]
    public async Task AnalysisAndOverridesPersistInMigratedProjects()
    {
        using var folder = new TestFolder(); var path = folder.File("analysis.albumproject"); var p = folder.Image();
        await using (var store = new ProjectStore(path))
        {
            await store.InitialiseAsync(); await store.AddSourceAsync(new("local", "Test", folder.Path)); await store.UpsertPhotosAsync([p]);
            p.AnalysisJson = "{\"version\":2}"; p.BestShotOverride = true; p.Quality = 85; await store.SaveReviewAsync([p]);
        }
        await using var reopened = new ProjectStore(path); await reopened.InitialiseAsync(); var stored = Assert.Single(await reopened.ReadPhotosAsync());
        Assert.Equal(p.AnalysisJson, stored.AnalysisJson); Assert.True(stored.BestShotOverride); Assert.Equal(85, stored.Quality);
    }
}
