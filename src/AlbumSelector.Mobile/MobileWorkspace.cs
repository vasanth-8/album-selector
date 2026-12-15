using System.Collections.ObjectModel;
using System.ComponentModel;
using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia.Media.Imaging;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Text.Json;

namespace AlbumSelector.Mobile;

public sealed partial class MobileWorkspace : ObservableObject, IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly SemaphoreSlim previewGate = new(1, 1);
    private readonly ImageService previews = new(Path.Combine(AppPaths.Cache, "mobile-preview"), 1);
    private readonly ProjectStore store;
    private readonly string workspaceDirectory;
    public MobileWorkspace(string? directory = null)
    {
        workspaceDirectory = directory ?? AppPaths.Data;
        Directory.CreateDirectory(workspaceDirectory);
        store = new(Path.Combine(workspaceDirectory, "Mobile.albumproject"));
        try
        {
            var settings = JsonSerializer.Deserialize<MobileSettings>(File.ReadAllText(Path.Combine(workspaceDirectory, "mobile-settings.json")));
            if (settings?.Analysis is not null && settings.Policy is not null && Enum.IsDefined(settings.Mode)) { settings.Analysis.Validate(); AnalysisOptions = settings.Analysis; Mode = settings.Mode; Policy = settings.Policy; }
        }
        catch (Exception e) when (e is IOException or JsonException or ArgumentException) { }
    }
    private CancellationTokenSource? analysis;
    private bool initialized;
    private bool applyingSnapshot;
    private long previewGeneration;
    private long comparisonGeneration;
    public ObservableCollection<Photo> Photos { get; } = [];
    public ObservableCollection<Photo> Visible { get; } = [];
    public ObservableCollection<string> Recommendations { get; } = [];
    public ProcessingPolicy Policy { get; set; } = new();
    public DeviceResources Device { get; set; } = new(true, null, false, false);
    public static Func<DeviceResources>? ProbeDevice { get; set; }
    public static Func<string, Stream>? OpenModelAsset { get; set; }
    public AnalysisMode Mode { get; set; } = AnalysisMode.Automatic;
    public BestShotOptions AnalysisOptions { get; } = new();
    private sealed record MobileSettings(AnalysisMode Mode, ProcessingPolicy Policy, BestShotOptions Analysis);
    public void SavePreferences()
    {
        string target = Path.Combine(workspaceDirectory, "mobile-settings.json");
        File.WriteAllText(target + ".tmp", JsonSerializer.Serialize(new MobileSettings(Mode, Policy, AnalysisOptions)));
        File.Move(target + ".tmp", target, true);
    }
    [ObservableProperty] private Photo? current;
    [ObservableProperty] private Bitmap? preview;
    [ObservableProperty] private Bitmap? comparison;
    [ObservableProperty] private bool busy;
    [ObservableProperty] private string status = "Choose photographs to begin. Originals remain in their source library.";
    [ObservableProperty] private string search = "";
    [ObservableProperty] private string section = "Gallery";
    public string Counts => $"{Photos.Count:N0} photographs · {Photos.Count(p => p.IsSelected):N0} selected";
    public bool HasCurrent => Current is not null;
    public int PreviewColumnSpan => Comparison is null ? 2 : 1;
    partial void OnComparisonChanged(Bitmap? value) => OnPropertyChanged(nameof(PreviewColumnSpan));

    public async Task InitializeAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (initialized) return;
            await store.InitialiseAsync();
            await store.AddSourceAsync(new("mobile-imports", "Imported photographs", Path.Combine(workspaceDirectory, "Originals")));
            foreach (var p in await store.ReadPhotosAsync()) Attach(p);
            initialized = true; Refresh();
            if (Photos.Count > 0) Status = "Project restored. Review changes save automatically.";
        }
        finally { gate.Release(); }
    }
    private void Attach(Photo photo)
    {
        photo.PropertyChanged += ReviewChanged; Photos.Add(photo);
    }
    private async void ReviewChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (applyingSnapshot || !initialized || sender is not Photo photo) return;
        try
        {
            await gate.WaitAsync();
            try { await store.SaveReviewAsync([photo]); }
            finally { gate.Release(); }
            if (args.PropertyName == nameof(Photo.IsSelected)) OnPropertyChanged(nameof(Counts));
        }
        catch (Exception e) { Status = "Save failed: " + e.Message; }
    }
    public async Task<int> ApplySnapshotAsync(PortableReviewSnapshot snapshot)
    {
        int count;
        applyingSnapshot = true;
        try { count = ReviewSnapshotService.Apply(snapshot, Photos, false); }
        finally { applyingSnapshot = false; }
        await SaveAsync(); Refresh(); return count;
    }
    public async Task SaveAsync()
    {
        if (!initialized) return;
        await gate.WaitAsync();
        try { await store.SaveReviewAsync(Photos.ToArray()); }
        finally { gate.Release(); }
    }
    public async Task ImportAsync(PhotoReference reference, Func<CancellationToken, Task<Stream>> open, CancellationToken ct)
    {
        await InitializeAsync();
        var photo = await new StreamPhotoImporter(Path.Combine(workspaceDirectory, "Originals")).ImportAsync(reference, open, ct);
        await gate.WaitAsync(ct);
        try
        {
            var existing = Photos.FirstOrDefault(p => p.Id == photo.Id);
            if (existing is not null) photo.RelativePath = existing.RelativePath;
            await store.UpsertPhotosAsync([photo], ct);
            if (existing is null) Attach(photo);
            else { existing.Path = photo.Path; existing.Size = photo.Size; existing.ModifiedUtc = photo.ModifiedUtc; }
            Refresh();
        }
        finally { gate.Release(); }
    }
    partial void OnSearchChanged(string value) => Refresh();
    partial void OnSectionChanged(string value) => Refresh();
    private HashSet<string> bestChoices = new(StringComparer.Ordinal), duplicates = new(StringComparer.Ordinal);
    public event Action? ThumbnailMarkersChanged;
    public bool IsBestChoice(Photo photo) => bestChoices.Contains(photo.Id);
    public bool IsDuplicate(Photo photo) => duplicates.Contains(photo.Id);
    public void Refresh()
    {
        bestChoices = Photos.Where(p => p.SimilarGroup is not null && p.Quality is not null).GroupBy(p => p.SimilarGroup).Where(g => g.Count() > 1)
            .Select(g => g.OrderByDescending(p => p.BestShotOverride).ThenByDescending(p => p.Quality).ThenBy(p => p.Name, NaturalComparer.Instance).First().Id).ToHashSet(StringComparer.Ordinal);
        duplicates = Photos.Where(p => p.DuplicateGroup is not null).GroupBy(p => p.DuplicateGroup).Where(g => g.Count() > 1).SelectMany(g => g.Select(p => p.Id)).ToHashSet(StringComparer.Ordinal);
        var query = Photos.Where(p => p.Name.Contains(Search, StringComparison.OrdinalIgnoreCase)
            || p.Category.Contains(Search, StringComparison.OrdinalIgnoreCase));
        if (Section == "Selected") query = query.Where(p => p.IsSelected);
        if (Section == "Best Shots") query = query.OrderByDescending(p => p.BestShotOverride).ThenByDescending(p => p.Quality);
        Visible.Clear(); foreach (var p in query) Visible.Add(p);
        OnPropertyChanged(nameof(Counts));
        ThumbnailMarkersChanged?.Invoke();
    }
    partial void OnCurrentChanged(Photo? value) { OnPropertyChanged(nameof(HasCurrent)); _ = LoadPreviewAsync(value); }
    private async Task LoadPreviewAsync(Photo? value)
    {
        long generation = Interlocked.Increment(ref previewGeneration);
        try
        {
            await previewGate.WaitAsync();
            try
            {
                if (generation != previewGeneration) return;
                Bitmap? image = null;
                if (value is not null)
                {
                    var bytes = await previews.ThumbnailAsync(value, 1280);
                    if (generation != previewGeneration) return;
                    using var stream = new MemoryStream(bytes); image = new Bitmap(stream);
                }
                var old = Preview; Preview = image; old?.Dispose();
            }
            finally { previewGate.Release(); }
        }
        catch (Exception e) { if (generation == previewGeneration) Status = "Preview unavailable: " + e.Message; }
    }
    public async Task PinComparisonAsync()
    {
        var photo = Current; if (photo is null) return;
        long generation = Interlocked.Increment(ref comparisonGeneration);
        await previewGate.WaitAsync();
        try
        {
            if (generation != comparisonGeneration) return;
            var bytes = await previews.ThumbnailAsync(photo, 1280);
            if (generation != comparisonGeneration) return;
            using var stream = new MemoryStream(bytes); var image = new Bitmap(stream);
            var old = Comparison; Comparison = image; old?.Dispose();
        }
        finally { previewGate.Release(); }
    }
    public async Task FindDuplicatesAsync()
    {
        if (Busy) return;
        Busy = true; analysis = new();
        try
        {
            var groups = await Task.Run(() => new DuplicateFinder().FindAsync(Photos.ToArray(), new Progress<ExportProgress>(p => Status = $"Checking duplicates: {p.Completed}/{p.Total}"), analysis.Token));
            await SaveAsync(); Refresh(); Status = $"{groups.Count} duplicate groups marked on thumbnails. Originals are unchanged.";
        }
        catch (OperationCanceledException) { Status = "Duplicate scan cancelled."; }
        finally { Busy = false; analysis.Dispose(); analysis = null; }
    }

    public async Task AnalyseAsync()
    {
        if (Busy) return;
        if (Photos.Count == 0) { Status = "Import photographs before starting analysis."; return; }
        if (ProbeDevice is not null) Device = ProbeDevice();
        if (!Policy.CanProcess(Device)) { Status = "Analysis paused by battery, temperature or memory settings."; return; }
        Busy = true; analysis = new();
        try
        {
            var photos = Photos.ToArray();
            var options = new BestShotOptions
            {
                Mode = Mode,
                CandidateLimit = Policy.CandidateLimit,
                GroupAcrossFolders = true,
                Hardware = InferencePreference.CpuOnly,
                Weights = new(AnalysisOptions.Weights),
                MomentSeconds = AnalysisOptions.MomentSeconds,
                SceneThreshold = AnalysisOptions.SceneThreshold,
                SubjectThreshold = AnalysisOptions.SubjectThreshold
            };
            string models = Path.Combine(AppPaths.Data, "Models");
            if (Mode != AnalysisMode.GeneralQuality) await InstallModelsAsync(models, analysis.Token);
            var progress = new Progress<ExportProgress>(p => Status = $"Analysing {p.Completed}/{p.Total}: {p.File}");
            var result = await Task.Run(() => new BestShotService(models).AnalyseDetailedAsync(photos, options, progress, analysis.Token));
            await gate.WaitAsync();
            try { await store.UpsertPhotosAsync(Photos.ToArray()); await store.SaveReviewAsync(Photos.ToArray()); }
            finally { gate.Release(); }
            Recommendations.Clear();
            foreach (var group in result.Groups) Recommendations.Add($"{group.Recommendation.Name}: {group.Reason}");
            Status = $"{result.Groups.Count} similar groups · {result.Standalone.Count} unique photographs preserved · {result.Failures.Count} unavailable";
            Refresh();
        }
        catch (OperationCanceledException) { Status = "Analysis paused. Completed photo scores are retained."; }
        finally
        {
            // Save partial results even when the OS interrupts analysis.
            try { await gate.WaitAsync(); try { await store.UpsertPhotosAsync(Photos.ToArray()); await store.SaveReviewAsync(Photos.ToArray()); } finally { gate.Release(); } }
            finally { Busy = false; analysis.Dispose(); analysis = null; }
        }
    }
    private static async Task InstallModelsAsync(string directory, CancellationToken ct)
    {
        Directory.CreateDirectory(directory);
        foreach (string name in new[] { "face_detection_yunet_2023mar.onnx", "face_recognition_sface_2021dec_int8.onnx", "object_detection_nanodet_2022nov.onnx", "mobilenetv2-12.onnx", "imagenet-labels.txt" })
        {
            string target = Path.Combine(directory, name);
            if (File.Exists(target)) continue;
            using var resource = OpenModelAsset?.Invoke(name) ?? AssetLoader.Open(new Uri($"avares://AlbumSelector.Mobile/models/{name}"));
            string temp = target + ".partial";
            try
            {
                await using (var output = File.Create(temp)) await resource.CopyToAsync(output, ct);
                File.Move(temp, target, true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
    public void Suspend()
    {
        analysis?.Cancel();
        Interlocked.Increment(ref previewGeneration);
        Interlocked.Increment(ref comparisonGeneration);
        Dispatcher.UIThread.Post(() => { var old = Preview; Preview = null; old?.Dispose(); old = Comparison; Comparison = null; old?.Dispose(); });
        // Reviews are saved after every change, rather than relying on a background grace period.
    }
    public void Resume() => _ = LoadPreviewAsync(Current);
    public async ValueTask DisposeAsync()
    {
        analysis?.Cancel();
        foreach (var photo in Photos) photo.PropertyChanged -= ReviewChanged;
        await SaveAsync(); await store.DisposeAsync();
        Preview?.Dispose(); Comparison?.Dispose(); gate.Dispose();
    }
}
