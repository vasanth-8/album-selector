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
    private ProjectStore store;
    private readonly string workspaceDirectory;
    public string ProjectName => Path.GetFileNameWithoutExtension(store.FilePath);
    public IReadOnlyList<string> CategorySuggestions => Photos.Select(p => p.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c, StringComparer.CurrentCultureIgnoreCase).ToArray();
    public IReadOnlyList<string> Tags => PhotoTags.Names(Photos);
    [ObservableProperty] private string? tagFilter;
    private bool updatingTagFilter;
    public bool HasTagFilter => TagFilter is not null;
    partial void OnTagFilterChanged(string? value) { OnPropertyChanged(nameof(HasTagFilter)); if (!updatingTagFilter) Refresh(); }
    public void ToggleTagFilter(string tag) => TagFilter = TagFilter is not null && PhotoTags.Key(TagFilter) == PhotoTags.Key(tag) ? null : Tags.FirstOrDefault(t => PhotoTags.Key(t) == PhotoTags.Key(tag)) ?? tag;
    public async Task NewProjectAsync() => await OpenProjectAsync(ExportService.UniquePath(Path.Combine(workspaceDirectory, "Projects", "Album " + DateTime.Now.ToString("yyyy-MM-dd HHmmss") + ".albumproject")));
    public async Task OpenProjectAsync(string path)
    {
        if (Busy) throw new InvalidOperationException("Finish or cancel the current task before switching projects.");
        await SaveAsync(); previewRequest?.Cancel(); Drive.ClearPreviewCache();
        await gate.WaitAsync();
        try
        {
            var next = new ProjectStore(path); try { await next.InitialiseAsync(); } catch { await next.DisposeAsync(); throw; }
            await store.DisposeAsync(); store = next;
            await store.AddSourceAsync(new("mobile-imports", "Imported photographs", Path.Combine(workspaceDirectory, "Originals")));
            foreach (var photo in Photos) photo.PropertyChanged -= ReviewChanged;
            Photos.Clear(); Visible.Clear(); Current = null; lastReviews.Clear(); undo.Clear(); redo.Clear();
            currentFolder = null; categoryFilter = null; OnPropertyChanged(nameof(CurrentFolder)); OnPropertyChanged(nameof(CategoryFilter));
            var restored = (await store.ReadPhotosAsync()).ToList(); await DriveProjectRepair.ConsolidateAsync(store, restored);
            foreach (var photo in restored) Attach(photo);
            initialized = true;
        }
        finally { gate.Release(); }
        Refresh(); OnPropertyChanged(nameof(ProjectName)); await RestoreDriveSessionAsync(); Status = $"Opened {ProjectName}. Reviews preserved." + await MissingOriginalsNoticeAsync();
        await File.WriteAllTextAsync(Path.Combine(workspaceDirectory, "current-project.txt"), store.FilePath);
        new RecentProjectHistory(workspaceDirectory).Remember(store.FilePath);
    }
    public async Task BackupProjectAsync(string path) { await SaveAsync(); await gate.WaitAsync(); try { await store.BackupAsync(path); } finally { gate.Release(); } }
    public async Task<string> RemoveFolderAsync(PhotoFolderScope scope)
    {
        if (Busy) throw new InvalidOperationException("Finish the current task before removing a folder.");
        Busy = true;
        try
        {
            await SaveAsync(); previewRequest?.Cancel(); await gate.WaitAsync();
            string backup;
            try
            {
                backup = await store.RemoveFolderAsync(scope);
                foreach (var photo in Photos.Where(scope.Contains).ToArray()) { photo.PropertyChanged -= ReviewChanged; Photos.Remove(photo); lastReviews.Remove(photo.Id); }
                undo.Clear(); redo.Clear(); Recommendations.Clear(); Drive.ClearPreviewCache(); CurrentFolder = scope.RelativePath.Length == 0 ? null : new(scope.SourceId, ""); CategoryFilter = null;
            }
            finally { gate.Release(); }
            Refresh(); Status = "Folder removed from this project. Originals are unchanged. Backup: " + backup; return backup;
        }
        finally { Busy = false; }
    }
    public void CancelCurrentTask() { driveImport?.Cancel(); reconnect?.Cancel(); analysis?.Cancel(); previewRequest?.Cancel(); Drive.ClearPreviewCache(); Status = "Cancelling current task…"; }
    private CancellationTokenSource? driveImport;
    private CancellationTokenSource? reconnect;
    private TaskCompletionSource? idle;
    private bool disposed;
    partial void OnBusyChanged(bool value) { if (value) idle = new(TaskCreationOptions.RunContinuationsAsynchronously); else idle?.TrySetResult(); }
    [ObservableProperty] private string? categoryFilter;
    [ObservableProperty] private PhotoFolderScope? currentFolder;
    public string FolderLabel(PhotoFolderScope folder)
    {
        string name = Photos.FirstOrDefault(p => p.SourceId == folder.SourceId)?.SourceName ?? "Unavailable source";
        var sameNames = Photos.Where(p => p.SourceName == name).Select(p => p.SourceId).Distinct().Order(StringComparer.Ordinal).ToArray();
        if (sameNames.Length > 1) name += " (source " + (Array.IndexOf(sameNames, folder.SourceId) + 1) + ")";
        return name + (folder.RelativePath.Length > 0 ? " / " + folder.RelativePath : "");
    }
    public string CurrentPhotoPath => Current is { } photo ? photo.SourceId == "mobile-imports" ? photo.Name : photo.RelativePath : "";
    public string ViewScope => CurrentFolder is { } folder ? FolderLabel(folder) + " · includes subfolders"
        : CategoryFilter is { } category ? "Category: " + category : "All sources and folders";
    public async Task<IReadOnlyList<RecentProjectEntry>> ReadRecentProjectsAsync()
    {
        await InitializeAsync(); return new RecentProjectHistory(workspaceDirectory).Find(store.FilePath);
    }
    public async Task<IReadOnlyList<PhotoSource>> ReadImportedSourcesAsync()
    {
        await InitializeAsync();
        var sources = (await store.ReadSourcesAsync()).Where(s => s.Id != "mobile-imports" || Photos.Any(p => p.SourceId == s.Id)).ToList();
        foreach (var group in Photos.GroupBy(p => p.SourceId))
            if (!sources.Any(s => s.Id == group.Key)) sources.Add(new(group.Key, group.First().SourceName, "", "import"));
        return sources;
    }
    public IReadOnlyList<PhotoFolderScope> AvailableFolders()
    {
        var folders = new List<PhotoFolderScope>();
        foreach (var source in Photos.GroupBy(p => p.SourceId))
        {
            folders.Add(new(source.Key, ""));
            var paths = new SortedSet<string>(NaturalComparer.Instance);
            if (source.Key != "mobile-imports") foreach (var photo in source)
            {
                string path = photo.Folder;
                while (path.Length > 0) { paths.Add(path); int slash = path.LastIndexOf('/'); path = slash < 0 ? "" : path[..slash]; }
            }
            folders.AddRange(paths.Select(path => new PhotoFolderScope(source.Key, path)));
        }
        return folders;
    }
    partial void OnCategoryFilterChanged(string? value) { if (value is not null) { currentFolder = null; OnPropertyChanged(nameof(CurrentFolder)); } Refresh(); }
    partial void OnCurrentFolderChanged(PhotoFolderScope? value) { if (value is not null) { categoryFilter = null; OnPropertyChanged(nameof(CategoryFilter)); } Refresh(); }
    public GoogleDriveService Drive { get; }
    public event Action? ThumbnailsInvalidated;
    private Task? restoringDrive;
    public Task RestoreDriveSessionAsync()
    {
        if (restoringDrive is { IsCompleted: false }) return restoringDrive;
        if (Drive.NativeAuthorization is null || !Photos.Any(p => p.DriveId is not null && !GoogleDriveService.IsPublic(p))) return Task.CompletedTask;
        return restoringDrive = RestoreAsync();
        async Task RestoreAsync()
        {
            bool ownBusy = !Busy; if (ownBusy) Busy = true;
            reconnect = new();
            Status = "Connecting Google Drive…";
            try { if (!Drive.IsConnected) await Drive.ConnectNativeAsync(reconnect.Token); ThumbnailsInvalidated?.Invoke(); _ = LoadPreviewAsync(Current); Status = "Google Drive connected. Reviews restored."; }
            catch (Exception e) { Status = "Drive connection: " + e.Message; }
            finally { reconnect.Dispose(); reconnect = null; if (ownBusy) Busy = false; }
        }
    }
    public async Task OpenDriveLinkAsync(string link, CancellationToken ct = default)
    {
        if (Busy) return;
        Busy = true;
        driveImport = CancellationTokenSource.CreateLinkedTokenSource(ct);
        ct = driveImport.Token;
        try
        {
            await InitializeAsync(); Status = "Opening Drive link…";
            var imported = await Drive.ImportLinkAsync(link, Drive.ConnectNativeAsync, ct, new Progress<string>(text => Status = text));
            static string Key(PhotoSource source) => GoogleDriveService.ParseLink(source.Location).Id;
            var source = (await store.ReadSourcesAsync(ct)).FirstOrDefault(s => s.Kind.StartsWith("drive", StringComparison.Ordinal) &&
                (s.Location == imported.Source.Location || (Uri.IsWellFormedUriString(s.Location, UriKind.Absolute) && Key(s) == Key(imported.Source)))) ?? imported.Source;
            foreach (var photo in imported.Photos) photo.SourceId = source.Id;
            var included = await store.FilterIncludedAsync(imported.Photos, ct);
            var known = Photos.Where(p => p.DriveId is not null).ToDictionary(p => p.DriveId!, StringComparer.Ordinal);
            var added = new List<Photo>(); var updated = new List<Photo>();
            foreach (var photo in included)
            {
                if (known.TryGetValue(photo.DriveId!, out var old))
                {
                    if (old.Size != photo.Size || old.ModifiedUtc != photo.ModifiedUtc)
                    {
                        old.ContentHash = null; old.Quality = null; old.AnalysisJson = ""; old.AnalysisReason = "";
                        old.DuplicateGroup = null; old.SimilarGroup = null; old.Width = old.Height = 0;
                    }
                    old.Size = photo.Size; old.ModifiedUtc = photo.ModifiedUtc;
                    old.ThumbnailUrl = photo.ThumbnailUrl; old.ResourceKey = photo.ResourceKey ?? old.ResourceKey; updated.Add(old);
                }
                else { photo.SourceId = source.Id; photo.SourceName = source.Name; photo.Id = source.Id + ":" + photo.DriveId; known[photo.DriveId!] = photo; added.Add(photo); }
            }
            await gate.WaitAsync(ct);
            try { if (added.Count > 0) await store.AddSourceAsync(source, ct); await store.UpsertPhotosAsync(added.Concat(updated), ct); foreach (var photo in added) Attach(photo); }
            finally { gate.Release(); }
            applyingSnapshot = true; try { foreach (var photo in updated) photo.NotifyAnalysisChanged(); } finally { applyingSnapshot = false; }
            Refresh(); ThumbnailsInvalidated?.Invoke(); _ = LoadPreviewAsync(Current);
            Status = $"Added {added.Count} new Drive photographs; refreshed {updated.Count}. Selections preserved.";
        }
        catch (OperationCanceledException) { Status = "Drive import cancelled. Existing photographs and reviews are preserved."; }
        finally { driveImport.Dispose(); driveImport = null; Busy = false; }
    }
    public async Task RefreshDriveAsync()
    {
        if (Photos.Any(p => p.DriveId is not null && !GoogleDriveService.IsPublic(p)) && !Drive.IsConnected) await Drive.ConnectNativeAsync(default);
        foreach (var source in (await store.ReadSourcesAsync()).Where(s => s.Kind.StartsWith("drive", StringComparison.Ordinal)).ToArray())
            await OpenDriveLinkAsync(source.Location);
        ThumbnailsInvalidated?.Invoke(); _ = LoadPreviewAsync(Current);
    }
    public Task<byte[]> ThumbnailAsync(Photo photo, CancellationToken ct) => photo.DriveId is null ? previews.ThumbnailAsync(photo, 240, ct) : Drive.ThumbnailAsync(photo, ct);
    public MobileWorkspace(string? directory = null, GoogleDriveService? drive = null)
    {
        Drive = drive ?? new(new HttpClient { Timeout = TimeSpan.FromMinutes(3) }, new SecureCredentialStore());
        workspaceDirectory = directory ?? AppPaths.Data;
        Directory.CreateDirectory(workspaceDirectory);
        store = new(Path.Combine(workspaceDirectory, "Mobile.albumproject"));
        try
        {
            string path = File.ReadAllText(Path.Combine(workspaceDirectory, "current-project.txt")).Trim();
            if (Path.GetFullPath(path).StartsWith(Path.GetFullPath(workspaceDirectory) + Path.DirectorySeparatorChar, StringComparison.Ordinal) && File.Exists(path)) store = new(path);
        }
        catch (Exception e) when (e is IOException or ArgumentException) { }
        try
        {
            var settings = JsonSerializer.Deserialize<MobileSettings>(File.ReadAllText(Path.Combine(workspaceDirectory, "mobile-settings.json")));
            if (settings?.Analysis is not null && settings.Policy is not null && Enum.IsDefined(settings.Mode)) { settings.Analysis.Validate(); AnalysisOptions = settings.Analysis; Mode = settings.Mode; Policy = settings.Policy; HdPreview = settings.HdPreview; }
        }
        catch (Exception e) when (e is IOException or JsonException or ArgumentException) { }
    }
    private CancellationTokenSource? analysis;
    private bool initialized;
    private bool applyingSnapshot;
    private readonly Dictionary<string, ReviewSnapshot> lastReviews = new();
    private readonly Stack<ReviewSnapshot[]> undo = new(), redo = new();
    public async Task BulkReviewAsync(IEnumerable<Photo> photos, Action<Photo> action)
    {
        var items = photos.ToArray(); undo.Push(items.Select(ReviewSnapshot.Capture).ToArray()); redo.Clear();
        if (undo.Count > 50) { var frames = undo.Take(50).Reverse().ToArray(); undo.Clear(); foreach (var frame in frames) undo.Push(frame); }
        applyingSnapshot = true;
        try
        {
            long order = Photos.Select(p => p.SelectionOrder).DefaultIfEmpty().Max();
            foreach (var photo in items) { bool wasSelected = photo.IsSelected; action(photo); if (!wasSelected && photo.IsSelected) photo.SelectionOrder = ++order; lastReviews[photo.Id] = ReviewSnapshot.Capture(photo); }
        }
        finally { applyingSnapshot = false; }
        await SaveAsync(); Refresh();
    }
    public async Task UndoAsync() => await RestoreReviewAsync(undo, redo);
    public async Task RedoAsync() => await RestoreReviewAsync(redo, undo);
    private async Task RestoreReviewAsync(Stack<ReviewSnapshot[]> from, Stack<ReviewSnapshot[]> to)
    {
        if (!from.TryPop(out var frame)) return;
        to.Push(frame.Select(s => ReviewSnapshot.Capture(s.Photo)).ToArray()); applyingSnapshot = true;
        try { foreach (var snapshot in frame) { snapshot.Apply(); lastReviews[snapshot.Photo.Id] = ReviewSnapshot.Capture(snapshot.Photo); } }
        finally { applyingSnapshot = false; }
        await SaveAsync(); Refresh();
    }
    [ObservableProperty] private string sort = "Filename";
    partial void OnSortChanged(string value) => Refresh();
    [ObservableProperty] private bool descending;
    public string SortDirection => Descending ? "↓ Desc" : "↑ Asc";
    public string SortDirectionHelp => Descending ? "Descending order · tap for ascending" : "Ascending order · tap for descending";
    partial void OnDescendingChanged(bool value) { OnPropertyChanged(nameof(SortDirection)); OnPropertyChanged(nameof(SortDirectionHelp)); Refresh(); }
    private long previewGeneration;
    private CancellationTokenSource? previewRequest;
    public bool IsRefreshingView { get; private set; }
    public event Action? ViewRefreshed;
    private string previewQuality = "";
    public string PreviewSummary => Current is null ? "" : Current.Summary + " · " + previewQuality;
    public void Navigate(int delta) { if (Visible.Count > 0) Current = Visible[Math.Clamp(Visible.IndexOf(Current!) + delta, 0, Visible.Count - 1)]; }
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
    [ObservableProperty] private bool hdPreview;
    public int PreviewEdge => PreviewQuality.Edge(HdPreview);
    partial void OnHdPreviewChanged(bool value) { if (!initialized) return; Drive.ClearPreviewCache(); SavePreferences(); _ = LoadPreviewAsync(Current); }
    private sealed record MobileSettings(AnalysisMode Mode, ProcessingPolicy Policy, BestShotOptions Analysis, bool HdPreview = false);
    public void SavePreferences()
    {
        string target = Path.Combine(workspaceDirectory, "mobile-settings.json");
        File.WriteAllText(target + ".tmp", JsonSerializer.Serialize(new MobileSettings(Mode, Policy, AnalysisOptions, HdPreview)));
        File.Move(target + ".tmp", target, true);
    }
    [ObservableProperty] private Photo? current;
    [ObservableProperty] private Bitmap? preview;
    [ObservableProperty] private Bitmap? comparison;
    [ObservableProperty] private bool busy;
    [ObservableProperty] private string status = "Choose photographs to begin. Originals remain in their source library.";
    [ObservableProperty] private string search = "";
    [ObservableProperty] private string section = "Gallery";
    public string Counts => $"{Photos.Count:N0} photographs · {Visible.Count:N0} visible · {Photos.Count(p => p.IsSelected):N0} selected";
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
            var restored = (await store.ReadPhotosAsync()).ToList(); await DriveProjectRepair.ConsolidateAsync(store, restored);
            await store.AddSourceAsync(new("mobile-imports", "Imported photographs", Path.Combine(workspaceDirectory, "Originals")));
            foreach (var p in restored) Attach(p);
            initialized = true; Refresh();
            new RecentProjectHistory(workspaceDirectory).Remember(store.FilePath);
            if (Photos.Count > 0) Status = "Project restored. Review changes save automatically." + await MissingOriginalsNoticeAsync();
            _ = RestoreDriveSessionAsync();
        }
        finally { gate.Release(); }
    }
    private async Task<string> MissingOriginalsNoticeAsync()
    {
        var paths = Photos.Where(p => p.DriveId is null).Select(p => p.Path).ToArray();
        bool missing = await Task.Run(() => paths.Any(path => !File.Exists(path)));
        return missing ? " Some originals are unavailable. Select their source under Sources, then choose Relink source folder." : "";
    }
    private void Attach(Photo photo)
    {
        lastReviews[photo.Id] = ReviewSnapshot.Capture(photo);
        photo.PropertyChanged += ReviewChanged; Photos.Add(photo);
    }
    private async void ReviewChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (applyingSnapshot || !initialized || sender is not Photo photo) return;
        var targetStore = store;
        if (lastReviews.TryGetValue(photo.Id, out var before)) { undo.Push([before]); redo.Clear(); }
        if (args.PropertyName == nameof(Photo.IsSelected) && photo.IsSelected)
        { applyingSnapshot = true; try { photo.SelectionOrder = Photos.Max(p => p.SelectionOrder) + 1; } finally { applyingSnapshot = false; } }
        lastReviews[photo.Id] = ReviewSnapshot.Capture(photo);
        try
        {
            await gate.WaitAsync();
            try { if (ReferenceEquals(targetStore, store)) await targetStore.SaveReviewAsync([photo]); }
            finally { gate.Release(); }
            if (args.PropertyName == nameof(Photo.IsSelected)) OnPropertyChanged(nameof(Counts));
            if (undo.Count > 50) { var frames = undo.Take(50).Reverse().ToArray(); undo.Clear(); foreach (var frame in frames) undo.Push(frame); }
            Refresh();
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
    public async Task<int> ChangeCategoryAsync(string name, string? replacement)
    {
        name = PhotoLabels.Category(name); string next = PhotoLabels.Category(replacement); if (replacement is not null && next.Length == 0) throw new ArgumentException("Type a category name.");
        var affected = Photos.Where(p => p.Category == name).ToArray(); var current = Current; bool filtered = CategoryFilter == name;
        if (filtered) CategoryFilter = null;
        await BulkReviewAsync(affected, p => p.Category = next);
        if (filtered && next.Length > 0) CategoryFilter = next;
        if (current is not null && Visible.Contains(current)) Current = current;
        Status = $"Category updated on {affected.Length:N0} photographs."; return affected.Length;
    }
    public async Task<SourceRelinkPlan> PlanSourceRelinkAsync(string sourceId, IReadOnlyList<RelinkFile> files)
    {
        await InitializeAsync();
        var target = store;
        var source = (await target.ReadSourcesAsync()).SingleOrDefault(s => s.Id == sourceId) ?? throw new IOException("Select a saved source first.");
        if (!ReferenceEquals(target, store)) throw new IOException("The project changed while choosing a folder. Retry relinking.");
        return SourceRelinkPlanner.Create(source, Photos, files) with { ProjectPath = target.FilePath };
    }
    public async Task<SourceRelinkReport> RelinkSourceAsync(SourceRelinkPlan plan, string location, CancellationToken ct = default)
    {
        if (Busy) throw new InvalidOperationException("Finish or cancel the current task before relinking.");
        if (plan.Matches.Count == 0) throw new IOException("No saved photographs matched. Choose the equivalent original source root and retain its relative subfolders.");
        if (plan.ProjectPath != store.FilePath) throw new IOException("The project changed after the folder preview. Retry relinking.");
        Busy = true; driveImport = CancellationTokenSource.CreateLinkedTokenSource(ct); ct = driveImport.Token;
        string originals = Path.GetFullPath(Path.Combine(workspaceDirectory, "Originals"));
        string staging = Path.Combine(originals, "relinked-" + Guid.NewGuid().ToString("N"));
        bool committed = false;
        try
        {
            await SaveAsync();
            var prepared = new List<PreparedRelink>(); var importer = new StreamPhotoImporter(staging);
            foreach (var match in plan.Matches)
            {
                ct.ThrowIfCancellationRequested(); Status = $"Relinking {prepared.Count + 1}/{plan.Matches.Count}: {match.Expected.RelativePath}";
                var copy = await importer.ImportAsync(match.File.Reference, match.File.Open, ct);
                if (match.Expected.Size > 0 && match.Expected.Size != copy.Size) throw new IOException("Source size differs for " + match.Expected.RelativePath + ". No saved paths were changed.");
                if (!string.IsNullOrEmpty(match.Expected.Hash) && !string.Equals(match.Expected.Hash, copy.ContentHash, StringComparison.OrdinalIgnoreCase)) throw new IOException("Source content differs for " + match.Expected.RelativePath + ". No saved paths were changed.");
                prepared.Add(new(match.Expected, copy.Path, copy.Size, copy.ContentHash!));
            }
            await gate.WaitAsync(ct);
            string backup;
            try
            {
                backup = ExportService.UniquePath(store.FilePath + ".before-relink.albumproject");
                await store.BackupAsync(backup, ct);
                await store.RebindSourceFilesAsync(plan.Source, plan.Source.Id == "mobile-imports" ? originals : location, prepared, ct);
                committed = true;
                applyingSnapshot = true;
                try
                {
                    foreach (var file in prepared)
                    {
                        var photo = Photos.Single(p => p.Id == file.Expected.Id);
                        photo.Path = file.Path; photo.Size = file.Size; photo.ContentHash = file.Hash;
                    }
                }
                finally { applyingSnapshot = false; }
            }
            finally { gate.Release(); }
            ThumbnailsInvalidated?.Invoke(); Refresh(); _ = LoadPreviewAsync(Current);
            Status = $"Relinked {prepared.Count:N0} photographs; {plan.Missing.Count:N0} missing; {plan.Ambiguous.Count:N0} ambiguous. Selections and reviews preserved. Backup: {backup}";
            return new(prepared.Count, plan.Missing.Count, plan.Ambiguous.Count, backup);
        }
        catch (OperationCanceledException) { Status = "Relinking cancelled. Saved photo paths and reviews were preserved."; throw; }
        finally
        {
            try
            {
                if (!committed && Directory.Exists(staging))
                {
                    // Only this operation's flat private staging directory is disposable.
                    if (!Path.GetFullPath(staging).StartsWith(originals + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new IOException("Invalid relink staging path.");
                    foreach (var file in Directory.GetFiles(staging)) File.Delete(file);
                    Directory.Delete(staging);
                }
            }
            finally { driveImport.Dispose(); driveImport = null; Busy = false; }
        }
    }

    public async Task ImportAsync(PhotoReference reference, Func<CancellationToken, Task<Stream>> open, CancellationToken ct,
        PhotoSource? source = null, string? relativePath = null)
    {
        await InitializeAsync();
        if (source is not null && relativePath is not null)
        {
            await gate.WaitAsync(ct);
            try
            {
                var sources = await store.ReadSourcesAsync(ct);
                var ancestor = sources.FirstOrDefault(s => SourceFolderOverlap.TryRelative(s, source, out _));
                if (ancestor is not null)
                {
                    SourceFolderOverlap.TryRelative(ancestor, source, out string prefix);
                    relativePath = (prefix.Length == 0 ? "" : prefix + "/") + relativePath;
                    source = ancestor;
                }
                await store.AddSourceAsync(source, ct);
                foreach (var child in sources.Where(s => s.Id != source.Id && SourceFolderOverlap.TryRelative(source, s, out _)))
                {
                    SourceFolderOverlap.TryRelative(source, child, out string prefix);
                    await store.ReparentSourceAsync(child, source, prefix, ct);
                    foreach (var prior in Photos.Where(p => p.SourceId == child.Id))
                    {
                        prior.SourceId = source.Id; prior.SourceName = source.Name;
                        prior.RelativePath = (prefix.Length == 0 ? "" : prefix + "/") + prior.RelativePath;
                    }
                    if (CurrentFolder?.SourceId == child.Id) CurrentFolder = new(source.Id, prefix);
                }
            }
            finally { gate.Release(); }
        }
        if (source is not null && relativePath is not null && (await store.FilterIncludedAsync([new Photo { SourceId = source.Id, RelativePath = relativePath }], ct)).Length == 0) return;
        var photo = await new StreamPhotoImporter(Path.Combine(workspaceDirectory, "Originals")).ImportAsync(reference, open, ct);
        await Task.Run(() => LocalPhotoSource.ReadMetadata(photo), ct);
        if (source is not null && relativePath is not null)
        {
            photo.SourceId = source.Id; photo.SourceName = source.Name; photo.RelativePath = relativePath.Replace('\\', '/');
            photo.Category = photo.Folder;
            photo.Id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(source.Id + ":" + photo.RelativePath)));
        }
        await gate.WaitAsync(ct);
        try
        {
            var existing = Photos.FirstOrDefault(p => p.Id == photo.Id || (p.SourceId == photo.SourceId && p.RelativePath == photo.RelativePath));
            if (existing is not null)
            {
                photo.Id = existing.Id;
                photo.RelativePath = existing.RelativePath;
                if (existing.ContentHash == photo.ContentHash) { photo.Width = existing.Width; photo.Height = existing.Height; }
            }
            await store.AddSourceAsync(source ?? new("mobile-imports", "Imported photographs", Path.Combine(workspaceDirectory, "Originals")), ct);
            await store.UpsertPhotosAsync([photo], ct);
            if (existing is null) { await store.SaveReviewAsync([photo], ct); Attach(photo); }
            else
            {
                if (existing.ContentHash != photo.ContentHash)
                {
                    existing.Quality = null; existing.AnalysisReason = ""; existing.AnalysisJson = "";
                    existing.SimilarGroup = existing.DuplicateGroup = null; existing.Width = existing.Height = 0;
                }
                existing.Path = photo.Path; existing.ContentHash = photo.ContentHash; existing.Size = photo.Size; existing.ModifiedUtc = photo.ModifiedUtc;
                existing.CaptureUtc = photo.CaptureUtc; existing.Camera = photo.Camera;
                applyingSnapshot = true; try { existing.NotifyAnalysisChanged(); } finally { applyingSnapshot = false; }
                ThumbnailsInvalidated?.Invoke(); if (ReferenceEquals(Current, existing)) _ = LoadPreviewAsync(Current);
            }
            Refresh();
        }
        finally { gate.Release(); }
    }
    public async Task ImportBatchAsync(Func<CancellationToken, Task> import)
    {
        if (Busy) return;
        Busy = true; driveImport = new();
        try { await import(driveImport.Token); }
        catch (OperationCanceledException) { Status = "Import cancelled. Completed photographs and reviews are retained."; }
        finally { driveImport.Dispose(); driveImport = null; Busy = false; }
    }
    public bool HasSearch => Search.Length > 0;
    partial void OnSearchChanged(string value) { OnPropertyChanged(nameof(HasSearch)); Refresh(); }
    partial void OnSectionChanged(string value) => Refresh();
    private HashSet<string> bestChoices = new(StringComparer.Ordinal), duplicates = new(StringComparer.Ordinal);
    public event Action? ThumbnailMarkersChanged;
    public bool IsBestChoice(Photo photo) => bestChoices.Contains(photo.Id);
    public bool IsDuplicate(Photo photo) => duplicates.Contains(photo.Id);
    public void Refresh()
    {
        if (TagFilter is not null && !Tags.Any(t => PhotoTags.Key(t) == PhotoTags.Key(TagFilter)))
        {
            updatingTagFilter = true; try { TagFilter = null; } finally { updatingTagFilter = false; }
        }
        OnPropertyChanged(nameof(CategorySuggestions));
        var markers = ThumbnailStatus.Calculate(Photos); bestChoices = markers.BestChoices; duplicates = markers.Duplicates;
        var query = Photos.Where(p => $"{p.RelativePath} {p.Category} {p.Tags} {p.Camera}".Contains(Search, StringComparison.OrdinalIgnoreCase));
        if (Section == "Selected") query = query.Where(p => p.IsSelected);
        if (!string.IsNullOrEmpty(CategoryFilter)) query = query.Where(p => PhotoTags.Key(p.Category) == PhotoTags.Key(CategoryFilter));
        if (CurrentFolder is { } folder) query = query.Where(folder.Contains);
        if (Section == "Unselected") query = query.Where(p => !p.IsSelected);
        if (Section == "Favourites") query = query.Where(p => p.IsFavourite);
        if (TagFilter is not null) query = query.Where(p => PhotoTags.Contains(p, TagFilter));
        if (Section == "Rejected") query = query.Where(p => !p.IsSelected);
        if (Section == "1+ stars") query = query.Where(p => p.Rating >= 1);
        if (Section == "2+ stars") query = query.Where(p => p.Rating >= 2);
        if (Section == "3+ stars") query = query.Where(p => p.Rating >= 3);
        if (Section == "4+ stars") query = query.Where(p => p.Rating >= 4);
        if (Section == "5 stars") query = query.Where(p => p.Rating == 5);
        if (Section == "Duplicates") query = query.Where(p => p.DuplicateGroup is not null);
        if (Section == "Similar groups") query = query.Where(p => p.SimilarGroup is not null);
        query = Sort switch { "Rating" => query.OrderBy(p => p.Rating), "Quality" => query.OrderBy(p => p.Quality), "Size" => query.OrderBy(p => p.Size), "Selection order" => query.OrderBy(p => p.SelectionOrder), "Category" => query.OrderBy(p => p.Category).ThenBy(p => p.Name, NaturalComparer.Instance), _ => query.OrderBy(p => p.Name, NaturalComparer.Instance) };
        if (Sort == "Capture date") query = query.OrderBy(p => p.CaptureUtc ?? p.ModifiedUtc);
        if (Sort == "Modified date") query = query.OrderBy(p => p.ModifiedUtc);
        if (Descending) query = query.Reverse();
        if (Section == "Best Shots") query = query.OrderByDescending(p => p.BestShotOverride).ThenByDescending(p => p.Quality);
        var desired = query.ToArray(); var oldCurrent = Current; int oldIndex = Visible.IndexOf(Current!);
        IsRefreshingView = true;
        try
        {
            for (int i = 0; i < desired.Length; i++)
            {
                if (i < Visible.Count && ReferenceEquals(Visible[i], desired[i])) continue;
                int existing = Visible.IndexOf(desired[i]);
                if (existing >= 0) Visible.Move(existing, i); else Visible.Insert(i, desired[i]);
            }
            while (Visible.Count > desired.Length) Visible.RemoveAt(Visible.Count - 1);
        }
        finally { IsRefreshingView = false; }
        if (oldCurrent is not null) Current = desired.Contains(oldCurrent) ? oldCurrent : desired.ElementAtOrDefault(Math.Clamp(oldIndex, 0, Math.Max(0, desired.Length - 1)));
        OnPropertyChanged(nameof(Counts));
        OnPropertyChanged(nameof(ViewScope));
        ThumbnailMarkersChanged?.Invoke();
        ViewRefreshed?.Invoke();
    }
    partial void OnCurrentChanged(Photo? value) { OnPropertyChanged(nameof(HasCurrent)); OnPropertyChanged(nameof(PreviewSummary)); OnPropertyChanged(nameof(CurrentPhotoPath)); if (!IsRefreshingView) _ = LoadPreviewAsync(value); }
    private async Task LoadPreviewAsync(Photo? value)
    {
        if (disposed) return;
        long generation = Interlocked.Increment(ref previewGeneration);
        previewRequest?.Cancel(); previewRequest?.Dispose(); previewRequest = new(); var ct = previewRequest.Token;
        previewQuality = HdPreview ? "Loading HD preview…" : "Loading standard preview…"; OnPropertyChanged(nameof(PreviewSummary));
        try
        {
            await previewGate.WaitAsync(ct);
            try
            {
                if (generation != previewGeneration) return;
                Bitmap? image = null;
                if (value is not null)
                {
                    if (value.DriveId is not null && !Drive.HasCachedPreview(value, PreviewEdge))
                    {
                        try { var thumb = await Drive.ThumbnailAsync(value, ct); if (generation == previewGeneration) { var oldThumb = Preview; Preview = new Bitmap(new MemoryStream(thumb)); oldThumb?.Dispose(); } } catch (Exception e) when (e is not OperationCanceledException) { }
                    }
                    var bytes = value.DriveId is null ? await previews.PreviewAsync(value, PreviewEdge, ct) : await Drive.PreviewAsync(value, previews, ct, PreviewEdge);
                    if (generation != previewGeneration) return;
                    using var stream = new MemoryStream(bytes); image = new Bitmap(stream);
                    if (value.DriveId is not null) await SaveDimensionsAsync(value, ct);
                    else if (value.Width == 0)
                    {
                        using var source = File.OpenRead(value.Path); using var codec = SkiaSharp.SKCodec.Create(source);
                        if (codec is not null) { value.Width = codec.Info.Width; value.Height = codec.Info.Height; await SaveDimensionsAsync(value, ct); }
                    }
                }
                var old = Preview; Preview = image; old?.Dispose();
                previewQuality = HdPreview ? "HD preview" : "Standard preview";
                OnPropertyChanged(nameof(PreviewSummary));
                if (value is not null)
                {
                    int index = Visible.IndexOf(value);
                    foreach (int neighbor in new[] { index - 1, index + 1 }) if (neighbor >= 0 && neighbor < Visible.Count && Visible[neighbor].DriveId is not null) _ = PrefetchAsync(Visible[neighbor]);
                }
            }
            finally { previewGate.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (generation == previewGeneration) { previewQuality = Preview is null ? "Preview unavailable" : "Thumbnail only; sharper preview unavailable"; OnPropertyChanged(nameof(PreviewSummary)); Status = "Preview unavailable: " + e.Message; } }
    }
    private async Task SaveDimensionsAsync(Photo photo, CancellationToken ct)
    {
        var targetStore = store;
        await gate.WaitAsync(ct);
        try { if (!disposed && ReferenceEquals(targetStore, store) && Photos.Contains(photo)) await targetStore.SaveImageDimensionsAsync(photo); }
        finally { gate.Release(); }
    }
    private async Task PrefetchAsync(Photo photo) { try { await Drive.PreviewAsync(photo, previews, default, PreviewEdge); } catch { } }
    public async Task PinComparisonAsync()
    {
        var photo = Current; if (photo is null) return;
        long generation = Interlocked.Increment(ref comparisonGeneration);
        await previewGate.WaitAsync();
        try
        {
            if (generation != comparisonGeneration) return;
            var bytes = photo.DriveId is null ? await previews.PreviewAsync(photo, PreviewEdge) : await Drive.PreviewAsync(photo, previews, default, PreviewEdge);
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
            var groups = await Task.Run(() => new DuplicateFinder().FindAsync(Photos.ToArray(), new Progress<ExportProgress>(p => Status = $"Checking duplicates: {p.Completed}/{p.Total}"), analysis.Token, new OriginalPhotoSource(Drive)));
            await SaveAsync(); Refresh(); Status = $"{groups.Count} identical-copy groups. One Best choice is marked per group. Originals are unchanged.";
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
            var result = await Task.Run(() => new BestShotService(models).AnalyseDetailedAsync(photos, options, progress, analysis.Token, new OriginalPhotoSource(Drive)));
            await gate.WaitAsync();
            try { await store.UpsertPhotosAsync(Photos.ToArray()); await store.SaveReviewAsync(Photos.ToArray()); }
            finally { gate.Release(); }
            Recommendations.Clear();
            applyingSnapshot = true; try { foreach (var photo in Photos) photo.NotifyAnalysisChanged(); } finally { applyingSnapshot = false; }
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
        if (Drive.IsAuthorizing) return;
        analysis?.Cancel();
        previewRequest?.Cancel(); Drive.ClearPreviewCache();
        Interlocked.Increment(ref previewGeneration);
        Interlocked.Increment(ref comparisonGeneration);
        Dispatcher.UIThread.Post(() => { var old = Preview; Preview = null; old?.Dispose(); old = Comparison; Comparison = null; old?.Dispose(); });
        AppPaths.ClearCachedImages();
        // Reviews are saved after every change, rather than relying on a background grace period.
    }
    public void Resume() { if (!Drive.IsAuthorizing) _ = LoadPreviewAsync(Current); }
    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        disposed = true;
        analysis?.Cancel(); driveImport?.Cancel(); reconnect?.Cancel(); previewRequest?.Cancel(); Drive.ClearPreviewCache();
        Interlocked.Increment(ref previewGeneration); Interlocked.Increment(ref comparisonGeneration);
        if (Busy && idle is not null) await idle.Task;
        foreach (var photo in Photos) photo.PropertyChanged -= ReviewChanged;
        await previewGate.WaitAsync();
        try { await SaveAsync(); await gate.WaitAsync(); try { await store.DisposeAsync(); } finally { gate.Release(); } Preview?.Dispose(); Comparison?.Dispose(); }
        finally { previewGate.Release(); previewRequest?.Dispose(); }
    }
}
