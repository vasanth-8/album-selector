using AlbumSelector.Core;
using AlbumSelector.Services;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class CopyConflictTests
{
    private static readonly CategoryOptions Flat = new(CategoryMode.Flat);
    private static Photo Original(TestFolder folder, string relative, byte value = 1)
    {
        string path = folder.File("sources/" + relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllBytes(path, [value, 10, 20, 30]);
        return new() { Path = path, RelativePath = relative, SourceName = "Camera A", Size = 4, ModifiedUtc = File.GetLastWriteTimeUtc(path), IsSelected = true };
    }
    private static string Target(TestFolder folder) => folder.File("destination");
    private static Task<CopyExportPlan> Plan(TestFolder folder, Photo[] photos, FilenameConflictPolicy policy = FilenameConflictPolicy.AskOnce) =>
        CopyExportPlanner.PlanAsync(Target(folder), photos, Flat, new() { Policy = policy }, ct: TestContext.Current.CancellationToken);

    [Fact]
    public async Task DefaultRequiresOneBatchDecisionBeforeWritingAnyOriginal()
    {
        using var folder = new TestFolder(); var a = Original(folder, "Wedding/IMG.jpg"); var b = Original(folder, "Reception/IMG.jpg", 2);
        var plan = await Plan(folder, [a, b]);
        Assert.True(plan.RequiresReview); Assert.Equal(2, plan.ConflictingCount); Assert.Equal(0, plan.NonConflictingCount);
        Assert.Empty(Directory.GetFiles(Target(folder)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => PlannedCopyExporter.ExecuteAsync(plan));
        int prompts = 0;
        var report = await PlannedCopyExporter.ExecuteAsync(plan.Confirm(), ask: (_, _) => { prompts++; throw new Exception("Unexpected prompt"); });
        Assert.Equal(0, prompts); Assert.Equal(2, report.Copied); Assert.Equal(1, report.Renamed);
        Assert.Equal(plan.Entries.Select(e => e.ProposedPath), report.Entries.Select(e => e.ActualDestination));
        Assert.All(report.Entries, e => Assert.False(e.RuntimeDifference));
        Assert.Equal(new byte[] { 2, 10, 20, 30 }, await File.ReadAllBytesAsync(Path.Combine(Target(folder), plan.Entries[1].ProposedPath)));
        Assert.Equal(new byte[] { 1, 10, 20, 30 }, await File.ReadAllBytesAsync(a.Path));
    }

    [Theory]
    [InlineData(FilenameConflictPolicy.KeepBoth, 1, 1, 0, 0)]
    [InlineData(FilenameConflictPolicy.Skip, 0, 0, 1, 0)]
    [InlineData(FilenameConflictPolicy.Overwrite, 1, 0, 0, 1)]
    [InlineData(FilenameConflictPolicy.CompareHashes, 1, 1, 0, 0)]
    public async Task ExistingDestinationPoliciesProduceCorrectCountsAndPreserveSources(FilenameConflictPolicy policy, int copied, int renamed, int skipped, int overwritten)
    {
        using var folder = new TestFolder(); var photo = Original(folder, "Wedding/a.jpg"); Directory.CreateDirectory(Target(folder));
        string existing = Path.Combine(Target(folder), "a.jpg"); await File.WriteAllBytesAsync(existing, [9, 9, 9, 9]);
        var plan = await Plan(folder, [photo], policy);
        if (policy == FilenameConflictPolicy.Overwrite)
        {
            Assert.Throws<InvalidOperationException>(() => plan.Confirm());
            await Assert.ThrowsAsync<InvalidOperationException>(() => PlannedCopyExporter.ExecuteAsync(plan));
            plan = plan.Confirm(true);
        }
        var report = await PlannedCopyExporter.ExecuteAsync(plan);
        Assert.Equal(copied, report.Copied); Assert.Equal(renamed, report.Renamed); Assert.Equal(skipped, report.Skipped); Assert.Equal(overwritten, report.Overwritten);
        Assert.Equal(0, report.Failed);
        Assert.Equal(new byte[] { 1, 10, 20, 30 }, await File.ReadAllBytesAsync(photo.Path));
        Assert.Equal(policy == FilenameConflictPolicy.Overwrite ? new byte[] { 1, 10, 20, 30 } : new byte[] { 9, 9, 9, 9 }, await File.ReadAllBytesAsync(existing));
        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(report.ManifestPath!));
        var row = json.RootElement.GetProperty("Entries")[0];
        Assert.Equal("a.jpg", row.GetProperty("OriginalFilename").GetString());
        Assert.Equal("Wedding/a.jpg", row.GetProperty("OriginalRelativePath").GetString());
        Assert.Equal(report.Entries[0].ActualDestination, row.GetProperty("ActualDestination").GetString());
    }

    [Fact]
    public async Task HashPolicySkipsIdenticalAndRenamesDifferentSelectedContent()
    {
        using var folder = new TestFolder(); var a = Original(folder, "A/a.jpg"); var b = Original(folder, "B/a.jpg"); var c = Original(folder, "C/a.jpg", 3);
        var plan = await Plan(folder, [a, b, c], FilenameConflictPolicy.CompareHashes);
        Assert.Equal(new[] { CopyDisposition.Copy, CopyDisposition.Skip, CopyDisposition.Rename }, plan.Entries.Select(e => e.Action));
        var report = await PlannedCopyExporter.ExecuteAsync(plan);
        Assert.Equal(2, report.Copied); Assert.Equal(1, report.Skipped); Assert.Equal(1, report.Renamed); Assert.Equal(0, report.Failed);
    }

    [Fact]
    public async Task HashPolicyFindsAnEarlierRenamedIdenticalOriginalAndRecordsItsActualPath()
    {
        using var folder = new TestFolder(); var a = Original(folder, "A/a.jpg"); var b = Original(folder, "B/A.jpg");
        Directory.CreateDirectory(Target(folder)); File.WriteAllBytes(Path.Combine(Target(folder), "a.jpg"), [9]);
        var plan = await CopyExportPlanner.PlanAsync(Target(folder), [a, b], Flat, new() { Policy = FilenameConflictPolicy.CompareHashes }, rules: new(false, true));
        Assert.Equal(CopyDisposition.Rename, plan.Entries[0].Action); Assert.Equal(CopyDisposition.Skip, plan.Entries[1].Action);
        Assert.Equal(plan.Entries[0].ProposedPath, plan.Entries[1].ProposedPath);
        var report = await PlannedCopyExporter.ExecuteAsync(plan); Assert.Equal(1, report.Copied); Assert.Equal(1, report.Skipped); Assert.Equal(0, report.Failed);
        Assert.True(File.Exists(Path.Combine(Target(folder), report.Entries[1].ActualDestination!)));
    }

    [Fact]
    public async Task HashSkipIsRevalidatedWhenContentChangesAfterPreview()
    {
        using var folder = new TestFolder(); var a = Original(folder, "a.jpg"); Directory.CreateDirectory(Target(folder));
        File.Copy(a.Path, Path.Combine(Target(folder), a.Name));
        var plan = await Plan(folder, [a], FilenameConflictPolicy.CompareHashes);
        await File.WriteAllBytesAsync(a.Path, [8, 8, 8, 8]);
        var report = await PlannedCopyExporter.ExecuteAsync(plan);
        Assert.Equal(1, report.Failed); Assert.Equal(0, report.Skipped);
    }

    [Fact]
    public async Task GeneratedSuffixCannotTakeAnotherSelectedOriginalsName()
    {
        using var folder = new TestFolder(); var photos = new[] { Original(folder, "A/a.jpg"), Original(folder, "B/a.jpg"), Original(folder, "C/a (2).jpg") };
        var plan = await Plan(folder, photos, FilenameConflictPolicy.KeepBoth);
        Assert.Equal(new[] { "a.jpg", "a (3).jpg", "a (2).jpg" }, plan.Entries.Select(e => e.ProposedPath));
    }

    [Theory]
    [InlineData(ConflictRenameStrategy.NumericSuffix, "a (2).jpg")]
    [InlineData(ConflictRenameStrategy.ParentCategory, "a_Bride.jpg")]
    [InlineData(ConflictRenameStrategy.CompleteCategoryPath, "a_Wedding_Bride.jpg")]
    [InlineData(ConflictRenameStrategy.SourceName, "Camera A_a.jpg")]
    [InlineData(ConflictRenameStrategy.CustomTemplate, "Camera A_a_2.jpg")]
    public async Task StrategiesPreserveExtensionAndOnlyRenameConflicts(ConflictRenameStrategy strategy, string expected)
    {
        using var folder = new TestFolder(); var photos = new[] { Original(folder, "A/a.jpg"), Original(folder, "Wedding/Bride/a.jpg"), Original(folder, "unique.jpg") };
        var plan = await CopyExportPlanner.PlanAsync(Target(folder), photos, Flat, new() { Policy = FilenameConflictPolicy.KeepBoth, RenameStrategy = strategy, Template = "{source}_{name}_{n}" });
        Assert.Equal(expected, plan.Entries[1].ProposedPath); Assert.Equal("unique.jpg", plan.Entries[2].ProposedPath);
        var report = await PlannedCopyExporter.ExecuteAsync(plan); Assert.Equal(3, report.Copied); Assert.Equal(1, report.Renamed);
    }

    [Fact]
    public async Task ExplicitRenameAllAndIndividualFilenameOverridesArePlanned()
    {
        using var folder = new TestFolder(); var a = Original(folder, "A/a.jpg"); var b = Original(folder, "B/a.jpg");
        var overrides = new Dictionary<string, CopyConflictOverride> { [b.Id] = new(FilenameConflictPolicy.KeepBoth, "custom.jpg") };
        var plan = await CopyExportPlanner.PlanAsync(Target(folder), [a, b], Flat, new() { RenameOnlyConflicts = false }, overrides);
        Assert.Equal("a (2).jpg", plan.Entries[0].ProposedPath); Assert.Equal("custom.jpg", plan.Entries[1].ProposedPath);
        var report = await PlannedCopyExporter.ExecuteAsync(plan.Confirm()); Assert.Equal(2, report.Renamed);
        overrides[b.Id] = new(FilenameConflictPolicy.KeepBoth, "../bad.jpg");
        await Assert.ThrowsAsync<ArgumentException>(() => CopyExportPlanner.PlanAsync(Target(folder), [a, b], Flat, overrides: overrides));
    }

    [Fact]
    public async Task CaseAndUnicodeRulesAlsoApplyToExistingDestinationNamesAndDirectories()
    {
        using var folder = new TestFolder(); var a = Original(folder, "Wedding/café.jpg"); var b = Original(folder, "wedding/CAFÉ.jpg", 2);
        Directory.CreateDirectory(Path.Combine(Target(folder), "WEDDING"));
        await File.WriteAllBytesAsync(Path.Combine(Target(folder), "WEDDING", "cafe\u0301.jpg"), [7]);
        var plan = await CopyExportPlanner.PlanAsync(Target(folder), [a, b], new(), new() { Policy = FilenameConflictPolicy.KeepBoth }, rules: new(false, true));
        Assert.Equal(2, plan.ConflictingCount);
        Assert.All(plan.Entries, e => Assert.StartsWith("WEDDING/", e.ProposedPath));
        Assert.Equal(2, plan.Entries.Select(e => plan.NameRules.Key(e.ProposedPath)).Distinct().Count());
        var report = await PlannedCopyExporter.ExecuteAsync(plan); Assert.Equal(2, report.Copied); Assert.Equal(0, report.Failed);
        Assert.Single(Directory.GetDirectories(Target(folder)));
        Assert.Equal(new byte[] { 7 }, await File.ReadAllBytesAsync(Path.Combine(Target(folder), "WEDDING", "cafe\u0301.jpg")));
    }

    [Fact]
    public async Task SensitiveDestinationRetainsDistinctCaseNames()
    {
        using var folder = new TestFolder(); var a = Original(folder, "A/one.jpg"); var b = Original(folder, "B/ONE.jpg");
        var plan = await CopyExportPlanner.PlanAsync(Target(folder), [a, b], Flat, rules: new(true, false), archive: true);
        Assert.Equal(0, plan.ConflictingCount); Assert.Equal(new[] { "one.jpg", "ONE.jpg" }, plan.Entries.Select(e => e.ProposedPath));
    }

    [Fact]
    public async Task UnexpectedRuntimeConflictUsesConfirmedPolicyWithoutPromptAndReportsDifference()
    {
        using var folder = new TestFolder(); var a = Original(folder, "a.jpg"); var plan = await Plan(folder, [a]);
        await File.WriteAllBytesAsync(Path.Combine(Target(folder), a.Name), [9]);
        int prompts = 0;
        var report = await PlannedCopyExporter.ExecuteAsync(plan, ask: (_, _) => { prompts++; throw new Exception(); });
        Assert.Equal(0, prompts); Assert.Equal(1, report.Copied); Assert.Equal(1, report.Renamed); Assert.True(report.Entries[0].RuntimeDifference);
        Assert.Equal(new byte[] { 9 }, await File.ReadAllBytesAsync(Path.Combine(Target(folder), a.Name)));
    }

    [Fact]
    public async Task ChangedOverwriteDestinationIsPreservedWithoutNewAuthorization()
    {
        using var folder = new TestFolder(); var a = Original(folder, "a.jpg"); Directory.CreateDirectory(Target(folder));
        string target = Path.Combine(Target(folder), a.Name); await File.WriteAllBytesAsync(target, [9]);
        var plan = (await Plan(folder, [a], FilenameConflictPolicy.Overwrite)).Confirm(true);
        await File.WriteAllBytesAsync(target, [8]);
        var report = await PlannedCopyExporter.ExecuteAsync(plan);
        Assert.Equal(1, report.Failed); Assert.Equal(new byte[] { 8 }, await File.ReadAllBytesAsync(target));
    }

    [Fact]
    public async Task OptionalIndividualPromptOccursExactlyOncePerConflictAndCanCancelBatch()
    {
        using var folder = new TestFolder(); var photos = new[] { Original(folder, "A/a.jpg"), Original(folder, "B/a.jpg"), Original(folder, "C/a.jpg") };
        var plan = await Plan(folder, photos, FilenameConflictPolicy.AskIndividually); int prompts = 0;
        var report = await PlannedCopyExporter.ExecuteAsync(plan, ask: (_, _) => { prompts++; return Task.FromResult<CopyConflictOverride?>(null); });
        Assert.Equal(1, prompts); Assert.Equal(1, report.Copied); Assert.Equal(2, report.Cancelled);
    }

    [Fact]
    public async Task IndividualOverwriteDoesNotPromptTwiceOrOverwriteAnEarlierBatchCopy()
    {
        using var folder = new TestFolder(); var photo = Original(folder, "a.jpg"); Directory.CreateDirectory(Target(folder));
        await File.WriteAllBytesAsync(Path.Combine(Target(folder), "a.jpg"), [9]);
        var plan = await Plan(folder, [photo], FilenameConflictPolicy.AskIndividually); int prompts = 0;
        var report = await PlannedCopyExporter.ExecuteAsync(plan, ask: (_, _) => { prompts++; return Task.FromResult<CopyConflictOverride?>(new(FilenameConflictPolicy.Overwrite)); });
        Assert.Equal(1, prompts); Assert.Equal(1, report.Overwritten);
        var b = Original(folder, "B/a.jpg", 2);
        plan = (await Plan(folder, [photo, b], FilenameConflictPolicy.Overwrite)).Confirm(true);
        report = await PlannedCopyExporter.ExecuteAsync(plan); Assert.Equal(2, report.Copied); Assert.Equal(1, report.Renamed);
    }

    [Fact]
    public async Task MissingSourceAndCancellationLeaveNoPartialImagesAndAlwaysReport()
    {
        using var folder = new TestFolder(); var a = Original(folder, "a.jpg"); var b = Original(folder, "b.jpg");
        var plan = await Plan(folder, [a, b], FilenameConflictPolicy.KeepBoth); File.Delete(a.Path);
        var report = await PlannedCopyExporter.ExecuteAsync(plan); Assert.Equal(1, report.Failed); Assert.Equal(1, report.Copied);
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        report = await PlannedCopyExporter.ExecuteAsync(plan, ct: cancelled.Token);
        Assert.Equal(2, report.Cancelled); Assert.True(File.Exists(report.ManifestPath));
        Assert.Empty(Directory.GetFiles(Target(folder), "*.partial", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task SourceReplacementAndUnsafeTemplatesAreRejectedBeforeCopying()
    {
        using var folder = new TestFolder(); var a = Original(folder, "a.jpg");
        await Assert.ThrowsAsync<IOException>(() => CopyExportPlanner.PlanAsync(Path.GetDirectoryName(a.Path)!, [a], Flat, new() { Policy = FilenameConflictPolicy.Overwrite }));
        await Assert.ThrowsAsync<ArgumentException>(() => CopyExportPlanner.PlanAsync(Target(folder), [a], Flat, new() { RenameStrategy = ConflictRenameStrategy.CustomTemplate, Template = "../{name}" }));
    }

    [Fact]
    public async Task LargeBatchReservesNamesAndMatchesTheConfirmedPreview()
    {
        using var folder = new TestFolder(); var original = Original(folder, "a.jpg");
        var photos = Enumerable.Range(0, 2000).Select(i => new Photo { Path = original.Path, RelativePath = $"Folder{i}/a.jpg", Size = 4, ModifiedUtc = original.ModifiedUtc }).ToArray();
        var clock = Stopwatch.StartNew(); var plan = await Plan(folder, photos); double planning = clock.Elapsed.TotalMilliseconds;
        Assert.Equal(2000, plan.ConflictingCount); Assert.Equal(2000, plan.Entries.Select(e => e.ProposedPath).Distinct().Count());
        clock.Restart(); var report = await PlannedCopyExporter.ExecuteAsync(plan.Confirm());
        Assert.Equal(2000, report.Copied); Assert.Equal(1999, report.Renamed); Assert.Equal(0, report.Failed);
        Assert.Equal(plan.Entries.Select(e => e.ProposedPath), report.Entries.Select(e => e.ActualDestination));
        foreach (var entry in report.Entries) Assert.Equal(new byte[] { 1, 10, 20, 30 }, await File.ReadAllBytesAsync(Path.Combine(Target(folder), entry.ActualDestination!)));
        string? artifact = Environment.GetEnvironmentVariable("ALBUMSELECTOR_ARTIFACTS");
        if (!string.IsNullOrEmpty(artifact))
        { Directory.CreateDirectory(artifact); await File.WriteAllTextAsync(Path.Combine(artifact, "CONFLICT_BATCH_BENCHMARK.json"), JsonSerializer.Serialize(new { count = 2000, planningMilliseconds = planning, executionMilliseconds = clock.Elapsed.TotalMilliseconds, report.Summary })); }
    }

    [Fact]
    public void ConflictDefaultsAndNamedPresetsRoundTrip()
    {
        using var folder = new TestFolder(); var preferences = CopyExportPreferences.Load(folder.Path);
        Assert.Equal(FilenameConflictPolicy.AskOnce, preferences.Defaults.Policy); Assert.True(preferences.Defaults.RenameOnlyConflicts); Assert.True(preferences.Defaults.WriteManifest);
        preferences.Defaults = new() { Policy = FilenameConflictPolicy.CompareHashes, RenameStrategy = ConflictRenameStrategy.SourceName };
        preferences.Presets.Add(new("Flat wedding", new() { Policy = FilenameConflictPolicy.Skip }, Flat)); preferences.Save(folder.Path);
        var restored = CopyExportPreferences.Load(folder.Path); Assert.Equal(preferences.Defaults, restored.Defaults); Assert.Equal(FilenameConflictPolicy.Skip, Assert.Single(restored.Presets).Conflicts.Policy);
    }

    [Fact]
    public async Task ZipUsesTheSameConfirmedPreviewAndManifestWithHashDeduplication()
    {
        using var folder = new TestFolder(); var photos = new[] { Original(folder, "A/a.jpg"), Original(folder, "B/a.jpg"), Original(folder, "C/a.jpg", 3) };
        var plan = await CopyExportPlanner.PlanAsync("Photos", photos, Flat, new() { Policy = FilenameConflictPolicy.CompareHashes }, archive: true);
        using var output = new MemoryStream(); var report = await OriginalZipExporter.ExportPlannedAsync(output, plan, new LocalPhotoSource());
        Assert.Equal(2, report.Copied); Assert.Equal(1, report.Skipped); Assert.Equal(1, report.Renamed);
        output.Position = 0; using var zip = new ZipArchive(output);
        foreach (var entry in report.Entries.Where(e => e.Status == "Copied"))
        { var item = zip.GetEntry(entry.ActualDestination!)!; await using var input = item.Open(); Assert.Equal(entry.Sha256, Convert.ToHexString(await SHA256.HashDataAsync(input))); }
        Assert.NotNull(zip.GetEntry("Export-summary.json")); Assert.Equal(3, zip.Entries.Count);
    }

    [Fact]
    public async Task ConflictAppearingWhileReadingRemoteOriginalIsHandledBeforeFinalisation()
    {
        using var folder = new TestFolder(); var a = Original(folder, "a.jpg"); a.DriveId = "drive-file";
        var plan = await Plan(folder, [a], FilenameConflictPolicy.KeepBoth);
        var remote = new RemoteSource(() => { File.WriteAllBytes(Path.Combine(Target(folder), "a.jpg"), [9]); return new MemoryStream([1, 10, 20, 30]); });
        var report = await PlannedCopyExporter.ExecuteAsync(plan, remote);
        Assert.Equal(1, report.Copied); Assert.True(report.Entries[0].RuntimeDifference); Assert.Equal(1, report.Renamed);
        Assert.Equal(new byte[] { 9 }, await File.ReadAllBytesAsync(Path.Combine(Target(folder), "a.jpg")));
    }

    [Fact]
    public async Task RuntimeSkipAndCancellationAfterACompletedCopyAreReportedAccurately()
    {
        using var folder = new TestFolder(); var a = Original(folder, "a.jpg"); var b = Original(folder, "b.jpg");
        var plan = await Plan(folder, [a], FilenameConflictPolicy.Skip); File.WriteAllBytes(Path.Combine(Target(folder), "a.jpg"), [9]);
        var report = await PlannedCopyExporter.ExecuteAsync(plan); Assert.Equal(1, report.Skipped); Assert.True(report.Entries[0].RuntimeDifference);
        using var cancelled = new CancellationTokenSource();
        plan = await Plan(folder, [a, b], FilenameConflictPolicy.KeepBoth);
        report = await PlannedCopyExporter.ExecuteAsync(plan, progress: new ActionProgress(_ => cancelled.Cancel()), ct: cancelled.Token);
        Assert.Equal(1, report.Copied); Assert.Equal(1, report.Cancelled); Assert.True(File.Exists(report.ManifestPath));
        Assert.True(File.Exists(Path.Combine(Target(folder), report.Entries[0].ActualDestination!)));
    }

    [Fact]
    public async Task IndividualSkipCanSkipTheFirstMemberOfASelectedConflict()
    {
        using var folder = new TestFolder(); var a = Original(folder, "A/a.jpg"); var b = Original(folder, "B/a.jpg", 2);
        var plan = await CopyExportPlanner.PlanAsync(Target(folder), [a, b], Flat, overrides: new Dictionary<string, CopyConflictOverride> { [a.Id] = new(FilenameConflictPolicy.Skip) });
        var report = await PlannedCopyExporter.ExecuteAsync(plan.Confirm()); Assert.Equal(1, report.Copied); Assert.Equal(1, report.Skipped);
        Assert.Equal("a.jpg", report.Entries[1].ActualDestination);
    }

    [Fact]
    public async Task OverwriteCannotModifyAnUnselectedFileInsideTheSourceTree()
    {
        using var folder = new TestFolder(); var a = Original(folder, "A/a.jpg");
        string target = folder.File("sources/B"); Directory.CreateDirectory(target); File.WriteAllBytes(Path.Combine(target, "a.jpg"), [9]);
        await Assert.ThrowsAsync<IOException>(() => CopyExportPlanner.PlanAsync(target, [a], Flat, new() { Policy = FilenameConflictPolicy.Overwrite }));
        Assert.Equal(new byte[] { 9 }, File.ReadAllBytes(Path.Combine(target, "a.jpg")));
    }

    [Theory]
    [InlineData(CategoryMode.CaptureDate, "2026-01-02/a.jpg")]
    [InlineData(CategoryMode.Rating, "4 stars/a.jpg")]
    [InlineData(CategoryMode.Colour, "Blue/a.jpg")]
    public async Task ImmutablePlanPreservesExistingMetadataCategoryModes(CategoryMode mode, string expected)
    {
        using var folder = new TestFolder(); var photo = Original(folder, "a.jpg");
        photo.CaptureUtc = new DateTime(2026, 1, 2); photo.Rating = 4; photo.Colour = "Blue";
        var plan = await CopyExportPlanner.PlanAsync(Target(folder), [photo], new(mode));
        photo.CaptureUtc = null; photo.Rating = 1; photo.Colour = "Red";
        Assert.Equal(expected, plan.Entries[0].ProposedPath);
        var report = await PlannedCopyExporter.ExecuteAsync(plan); Assert.Equal(1, report.Copied);
        Assert.True(File.Exists(Path.Combine(Target(folder), expected)));
    }

    private sealed class ActionProgress(Action<ExportProgress> action) : IProgress<ExportProgress>
    { public void Report(ExportProgress value) => action(value); }
    private sealed class RemoteSource(Func<Stream> open) : IPhotoSource
    {
        public Task<Stream> OpenOriginalAsync(Photo photo, CancellationToken cancellationToken = default) => Task.FromResult(open());
        public IAsyncEnumerable<Photo> ScanAsync(PhotoSource source, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    [Fact]
    public async Task LongTamilAndEmojiNamesRemainPortableAndKeepTheirExtensions()
    {
        using var folder = new TestFolder(); var seed = Original(folder, "seed.jpg");
        string name = string.Concat(Enumerable.Repeat("தமிழ்📷", 30)) + ".JPG";
        var photos = new[] { new Photo { Path = seed.Path, RelativePath = "A/" + name, Size = 4 }, new Photo { Path = seed.Path, RelativePath = "B/" + name, Size = 4 } };
        var plan = await Plan(folder, photos, FilenameConflictPolicy.KeepBoth);
        Assert.All(plan.Entries, e => { Assert.EndsWith(".JPG", e.ProposedPath); Assert.InRange(System.Text.Encoding.UTF8.GetByteCount(e.ProposedPath), 1, 255); Assert.DoesNotContain('\uFFFD', e.ProposedPath); });
        Assert.NotEqual(plan.Entries[0].ProposedPath, plan.Entries[1].ProposedPath);
        var report = await PlannedCopyExporter.ExecuteAsync(plan); Assert.Equal(2, report.Copied); Assert.Equal(0, report.Failed); Assert.Equal(2, report.Renamed);
    }
}
