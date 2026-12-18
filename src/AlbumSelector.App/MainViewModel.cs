using AlbumSelector.Core;
using AlbumSelector.Services;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace AlbumSelector.App;

public sealed record FolderItem(string SourceId, string RelativePath, string Label)
{
    public string FullName => string.IsNullOrWhiteSpace(RelativePath) ? Label.Trim() : RelativePath;
    public override string ToString() => Label;
}
public sealed class PhotoRow(IEnumerable<Photo> photos, int columnCount = 4) : ObservableObject
{
    public ObservableCollection<Photo> Photos { get; } = new(photos);
    private int columns = columnCount;
    public int Columns { get => columns; set => SetProperty(ref columns, value); }
}
public sealed partial class MainViewModel : ObservableObject, IAsyncDisposable
{
    private ProjectStore? store;
    private readonly List<Photo> all = [];
    private readonly HashSet<Photo> dirty = [];
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private readonly DispatcherTimer autosave;
    private readonly DispatcherTimer searchTimer;
    private readonly Stack<ReviewSnapshot[]> undo = new(), redo = new();
    private CancellationTokenSource? operation;
    private CancellationTokenSource? previewRequest;
    private bool suppressHistory;
    private bool assigningSelectionOrder;
    private bool refreshQueued;
    private bool rebuildingFolders;
    private long selectionSequence;
    private string filter = "All photos";
    private readonly Dictionary<string, ReviewSnapshot> last = [];
    public UserPreferences Preferences { get; }
    public ImageService Images { get; private set; }
    public GoogleDriveService Drive { get; }
    private readonly string? driveConfigurationFile;
    public ObservableCollection<PhotoRow> Rows { get; } = [];
    public ObservableCollection<FolderItem> Folders { get; } = [];
    public ObservableCollection<PhotoSource> Sources { get; } = [];
    public ObservableCollection<string> Categories { get; } = [];
    public ObservableCollection<string> Tags { get; } = [];
    [ObservableProperty] private string? tagFilter;
    private bool updatingTags;
    public bool HasTags => Tags.Count > 0;
    public bool HasTagFilter => TagFilter is not null;
    partial void OnTagFilterChanged(string? value) { OnPropertyChanged(nameof(HasTagFilter)); if (!updatingTags) RefreshView(); }
    public void ToggleTagFilter(string tag) => TagFilter = TagFilter is not null && PhotoTags.Key(TagFilter) == PhotoTags.Key(tag) ? null : Tags.FirstOrDefault(t => PhotoTags.Key(t) == PhotoTags.Key(tag)) ?? tag;
    public ObservableCollection<Photo> Visible { get; } = [];
    public bool IsRefreshingView { get; private set; }
    public event Action? ViewRefreshed;
    public IReadOnlyList<Photo> All => all;
    public string[] Filters { get; } = ["All photos", "Selected", "Unselected", "Favourites", "1+ stars", "2+ stars", "3+ stars", "4+ stars", "5 stars"];
    public string[] Sorts { get; } = ["Filename", "Capture date", "Modified date", "Size", "Rating", "Selection order", "Category", "Quality"];
    [ObservableProperty] private string projectTitle = "Your next album starts here";
    [ObservableProperty] private string status = "Add a local folder to start. Originals always stay untouched.";
    [ObservableProperty] private string saveStatus = "No project open";
    [ObservableProperty] private string search = "";
    [ObservableProperty] private string sort = "Filename";
    [ObservableProperty] private bool descending;
    [ObservableProperty] private bool busy;
    [ObservableProperty] private string viewTitle = "All photographs";
    public string ViewScope => CurrentFolder is { } folder
        ? (Sources.FirstOrDefault(s => s.Id == folder.SourceId)?.Name ?? folder.Label.Trim())
            + (folder.RelativePath.Length > 0 ? " / " + folder.RelativePath : "") + " · includes subfolders"
        : CurrentCategory is { } category ? "Category: " + category : "The photographs worth keeping, all in one place.";
    [ObservableProperty] private string counts = "0 photographs";
    [ObservableProperty] private string selectionSummary = "0 selected";
    [ObservableProperty] private Photo? current;
    [ObservableProperty] private Bitmap? preview;
    [ObservableProperty] private string previewStatus = "Select a photograph to inspect it";
    [ObservableProperty] private FolderItem? currentFolder;
    [ObservableProperty] private string? currentCategory;
    [ObservableProperty] private string categoryInput = "";
    [ObservableProperty] private int columns = 4;
    public event Action? PreviewChanged;
    public event Action? ThumbnailsInvalidated;
    private HashSet<string> bestChoiceIds = new(StringComparer.Ordinal);
    public bool IsBestChoice(Photo photo) => bestChoiceIds.Contains(photo.Id);
    private HashSet<string> duplicateIds = new(StringComparer.Ordinal);
    public bool IsDuplicate(Photo photo) => duplicateIds.Contains(photo.Id);
    private bool adjacentPreloading;
    public int PreviewEdge => PreviewQuality.Edge(Preferences.HdPreview);
    public void SetHdPreview(bool enabled) { Preferences.HdPreview = enabled; Preferences.Save(); Drive.ClearPreviewCache(); LoadPreview(Current); }
    public void SetAdjacentPreloading(bool enabled) { adjacentPreloading = enabled; if (enabled) PrefetchAdjacent(); else if (Current is not null) Drive.RetainCurrentPreview(Current, PreviewEdge); else Drive.ClearPreviewCache(); }
    private void PrefetchAdjacent()
    {
        if (!adjacentPreloading || Current is null) return;
        int index = Visible.IndexOf(Current);
        if (index < 0) return;
        foreach (int neighbor in new[] { index - 1, index + 1 })
            if (neighbor >= 0 && neighbor < Visible.Count && Visible[neighbor].DriveId is not null) _ = PrefetchAsync(Visible[neighbor]);
        async Task PrefetchAsync(Photo photo) { try { await Drive.PreviewAsync(photo, Images, default, PreviewEdge); } catch { /* Optional prefetch must not interrupt navigation. */ } }
    }

    public MainViewModel(UserPreferences? preferences = null, GoogleDriveService? drive = null, string? driveConfigurationFile = null)
    {
        Drive = drive ?? new(new HttpClient { Timeout = TimeSpan.FromMinutes(3) }, new SecureCredentialStore());
        this.driveConfigurationFile = driveConfigurationFile;
        Preferences = preferences ?? UserPreferences.Load(); columns = Preferences.ThumbnailColumns;
        Images = new ImageService(AppPaths.Cache, Preferences.Workers);
        autosave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        autosave.Tick += async (_, _) => { autosave.Stop(); if (dirty.Count > 0) await FlushAsync(); };
        searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        searchTimer.Tick += (_, _) => { searchTimer.Stop(); RefreshView(); };
    }

    public bool HasSearch => Search.Length > 0;
    public string SortDirection => Descending ? "↓ Desc" : "↑ Asc";
    public string SortDirectionHelp => Descending ? "Descending order · click for ascending" : "Ascending order · click for descending";
    partial void OnSearchChanged(string value) { OnPropertyChanged(nameof(HasSearch)); searchTimer.Stop(); searchTimer.Start(); }
    partial void OnSortChanged(string value) => RefreshView();
    partial void OnDescendingChanged(bool value) { OnPropertyChanged(nameof(SortDirection)); OnPropertyChanged(nameof(SortDirectionHelp)); RefreshView(); }
    partial void OnColumnsChanged(int value) { Preferences.ThumbnailColumns = Math.Clamp(value, 2, 6); RefreshView(); }
    partial void OnCurrentFolderChanged(FolderItem? value) { if (rebuildingFolders) return; currentCategory = null; OnPropertyChanged(nameof(CurrentCategory)); OnPropertyChanged(nameof(ViewScope)); RefreshView(); }
    partial void OnCurrentCategoryChanged(string? value) { if (value is not null) { currentFolder = null; OnPropertyChanged(nameof(CurrentFolder)); } OnPropertyChanged(nameof(ViewScope)); RefreshView(); }
    public bool HasCurrent => Current is not null;
    partial void OnCurrentChanged(Photo? value) { OnPropertyChanged(nameof(HasCurrent)); LoadPreview(value); }

    public async Task OpenProjectAsync(string path)
    {
        await FlushAsync();
        if (dirty.Count > 0) throw new IOException("Project has unsaved changes. Resolve the save error before switching projects.");
        var next = new ProjectStore(path);
        try { await Task.Run(() => next.InitialiseAsync()); }
        catch { await next.DisposeAsync(); throw; }
        if (store is not null) await store.DisposeAsync(); store = next;
        foreach (var p in all) p.PropertyChanged -= PhotoChanged;
        all.Clear(); last.Clear(); dirty.Clear(); undo.Clear(); redo.Clear(); Sources.Clear();
        all.AddRange(await Task.Run(() => store.ReadPhotosAsync()));
        int duplicatesRemoved = await DriveProjectRepair.ConsolidateAsync(store, all);
        foreach (var s in await store.ReadSourcesAsync()) Sources.Add(s);
        foreach (var p in all) Attach(p);
        selectionSequence = all.Select(p => p.SelectionOrder).DefaultIfEmpty().Max();
        ProjectTitle = Path.GetFileNameWithoutExtension(path); SaveStatus = "Saved";
        string? driveNotice = null;
        if (all.Any(p => p.DriveId is not null && !GoogleDriveService.IsPublic(p)) && !Drive.IsConnected)
        {
            await RunAsync("Restoring Google Drive connection", ct => Drive.ConnectAsync(driveConfigurationFile ?? GoogleDriveService.OAuthConfigurationFile, ct));
            if (!Drive.IsConnected) driveNotice = Status;
        }
        Preferences.Remember(path); BuildFolders(); RefreshView();
        Status = $"Opened {ProjectTitle}. {all.Count:N0} photographs restored." + (duplicatesRemoved > 0 ? $" Consolidated {duplicatesRemoved:N0} repeated Drive entries; project backup saved." : "") + (driveNotice is null ? "" : " " + driveNotice);
    }

    private async Task EnsureProjectAsync()
    {
        if (store is null) await OpenProjectAsync(Path.Combine(AppPaths.Data, "Projects", $"Album {DateTime.Now:yyyy-MM-dd HHmmss}.albumproject"));
    }

    public async Task AddFolderAsync(string folder)
    {
        await EnsureProjectAsync();
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var requested = new PhotoSource(Guid.NewGuid().ToString("N"), Path.GetFileName(full), full);
        var existing = Sources.FirstOrDefault(s => SourceFolderOverlap.TryRelative(s, requested, out _));
        var source = existing ?? requested;
        await RunAsync("Scanning folder", async ct =>
        {
            await store!.AddSourceAsync(source, ct);
            foreach (var child in Sources.Where(s => s.Id != source.Id && SourceFolderOverlap.TryRelative(source, s, out _)).ToArray())
            {
                SourceFolderOverlap.TryRelative(source, child, out string prefix);
                await store.ReparentSourceAsync(child, source, prefix, ct);
                foreach (var photo in all.Where(p => p.SourceId == child.Id))
                {
                    photo.SourceId = source.Id; photo.SourceName = source.Name;
                    photo.RelativePath = (prefix.Length == 0 ? "" : prefix + "/") + photo.RelativePath;
                }
                Sources.Remove(child);
            }
            var identities = all.Where(p => p.SourceId == source.Id).ToDictionary(p => p.RelativePath, p => p.Id);
            var scanned = await Task.Run(async () =>
            {
                var items = new List<Photo>();
                await foreach (var p in new LocalPhotoSource().ScanAsync(source, ct)) items.Add(p);
                foreach (var p in items) if (identities.TryGetValue(p.RelativePath, out string? id)) p.Id = id;
                items = (await store.FilterIncludedAsync(items, ct)).ToList();
                for (int offset = 0; offset < items.Count; offset += 250) await store.UpsertPhotosAsync(items.Skip(offset).Take(250), ct);
                return items;
            }, ct);
            if (existing is null) Sources.Add(source);
            var known = all.ToDictionary(p => p.Id); bool reloadPreview = false;
            foreach (var p in scanned)
            {
                if (!known.TryGetValue(p.Id, out var old)) { all.Add(p); Attach(p); continue; }
                if (old.ModifiedUtc != p.ModifiedUtc || old.Size != p.Size)
                {
                    old.ModifiedUtc = p.ModifiedUtc; old.Size = p.Size; old.ContentHash = null;
                    old.DuplicateGroup = null; old.SimilarGroup = null; old.Quality = null;
                    old.Width = old.Height = 0; old.Camera = p.Camera; old.CaptureUtc = p.CaptureUtc;
                    if (ReferenceEquals(Current, old)) reloadPreview = true;
                }
            }
            BuildFolders(); RefreshView();
            if (existing is not null) ThumbnailsInvalidated?.Invoke();
            if (reloadPreview) LoadPreview(Current);
            Status = $"Scanned {scanned.Count:N0} photographs in {source.Name}. Selections preserved.";
        });
    }

    public async Task AddDriveAsync(string folderId, string name, bool publicAccess = false)
    {
        if (Uri.IsWellFormedUriString(folderId, UriKind.Absolute)) { await OpenDriveLinkAsync(folderId); return; }
        await EnsureProjectAsync();
        var source = Sources.FirstOrDefault(s => s.Kind.StartsWith("drive", StringComparison.Ordinal) && s.Location == folderId)
            ?? new PhotoSource((publicAccess ? GoogleDriveService.PublicSourcePrefix : "") + Guid.NewGuid().ToString("N"), name, folderId, publicAccess ? "drive-public" : "drive");
        await RunAsync("Browsing Google Drive", async ct =>
        {
            var items = new List<Photo>();
            await foreach (var p in Drive.ScanAsync(source, ct)) items.Add(p);
            items = (await store!.FilterIncludedAsync(items, ct)).ToList();
            var known = all.Where(p => p.DriveId is not null).Select(p => p.DriveId!).ToHashSet(StringComparer.Ordinal);
            items.RemoveAll(p => !known.Add(p.DriveId!));
            if (items.Count == 0) { ThumbnailsInvalidated?.Invoke(); LoadPreview(Current); Status = "Drive reconnected. These photographs are already in the project; selections preserved."; return; }
            await store!.AddSourceAsync(source, ct); await store.UpsertPhotosAsync(items, ct);
            if (!Sources.Any(s => s.Id == source.Id)) Sources.Add(source); foreach (var p in items) { all.Add(p); Attach(p); }
            BuildFolders(); RefreshView(); Status = $"Added {items.Count:N0} Drive photographs. Originals have not been downloaded.";
        });
    }

    public async Task OpenDriveLinkAsync(string link)
    {
        await EnsureProjectAsync();
        await RunAsync("Opening Drive link", async ct =>
        {
            var imported = await Drive.ImportLinkAsync(link, async token =>
            {
                Status = "Google sign-in is needed. Complete sign-in in your browser, then return here.";
                await Drive.ConnectAsync(driveConfigurationFile ?? GoogleDriveService.OAuthConfigurationFile, token);
                Status = "Signed in. Loading Drive photographs…";
            }, ct, new Progress<string>(message => { if (Busy) Status = message; }));
            Status = $"Saving {imported.Photos.Count:N0} Drive photographs to the project…";
            static string Key(PhotoSource source) => Uri.IsWellFormedUriString(source.Location, UriKind.Absolute) ? GoogleDriveService.ParseLink(source.Location).Id : source.Location;
            var source = Sources.FirstOrDefault(s => s.Kind.StartsWith("drive", StringComparison.Ordinal) && Key(s) == Key(imported.Source)) ?? imported.Source;
            foreach (var photo in imported.Photos) photo.SourceId = source.Id;
            var included = await store!.FilterIncludedAsync(imported.Photos, ct);
            var existing = all.Where(p => p.DriveId is not null).GroupBy(p => p.DriveId!).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            var added = new List<Photo>(); var updated = new List<Photo>();
            foreach (var photo in included)
            {
                if (existing.TryGetValue(photo.DriveId!, out var old))
                { old.ThumbnailUrl = photo.ThumbnailUrl; old.ResourceKey = photo.ResourceKey ?? old.ResourceKey; updated.Add(old); continue; }
                photo.SourceId = source.Id; photo.SourceName = source.Name; photo.Id = source.Id + ":" + photo.DriveId;
                existing.Add(photo.DriveId!, photo); added.Add(photo);
            }
            if (added.Count > 0)
            {
                await store!.AddSourceAsync(source, ct); if (!Sources.Any(s => s.Id == source.Id)) Sources.Add(source);
            }
            await store!.UpsertPhotosAsync(added.Concat(updated), ct);
            foreach (var photo in added) { all.Add(photo); Attach(photo); }
            BuildFolders(); RefreshView(); ThumbnailsInvalidated?.Invoke(); LoadPreview(Current);
            Status = $"Added {added.Count:N0} new Drive photographs; refreshed {updated.Count:N0} existing photographs. Selections preserved.";
        });
    }

    public async Task RefreshSourcesAsync()
    {
        if (all.Any(p => p.DriveId is not null && !GoogleDriveService.IsPublic(p)) && !Drive.IsConnected)
        {
            await RunAsync("Restoring Google Drive connection", ct => Drive.ConnectAsync(driveConfigurationFile ?? GoogleDriveService.OAuthConfigurationFile, ct));
            if (!Drive.IsConnected) return;
        }
        foreach (var source in Sources.GroupBy(s => (s.Kind, s.Location)).Select(g => g.First()).ToArray())
        {
            if (source.Kind == "local") await AddFolderAsync(source.Location);
            else if (source.Kind.StartsWith("drive", StringComparison.Ordinal)) await AddDriveAsync(source.Location, source.Name);
        }
        ThumbnailsInvalidated?.Invoke(); LoadPreview(Current);
    }

    private void Attach(Photo photo) { photo.PropertyChanged += PhotoChanged; last[photo.Id] = ReviewSnapshot.Capture(photo); }
    private void PhotoChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not Photo p) return;
        if (assigningSelectionOrder) return;
        last.TryGetValue(p.Id, out var before);
        if (e.PropertyName == nameof(Photo.IsSelected) && p.IsSelected && !suppressHistory)
        {
            assigningSelectionOrder = true;
            try { p.SelectionOrder = ++selectionSequence; } finally { assigningSelectionOrder = false; }
        }
        if (!suppressHistory && e.PropertyName is not nameof(Photo.SelectionOrder))
        {
            if (before is not null) { undo.Push([before]); TrimHistory(undo); }
            redo.Clear();
        }
        last[p.Id] = ReviewSnapshot.Capture(p); dirty.Add(p); SaveStatus = "Saving…";
        autosave.Start();
        if (suppressHistory) return;
        UpdateCounts(); if (e.PropertyName == nameof(Photo.Category)) RefreshCategories();
        if (AffectsView(e.PropertyName) && !refreshQueued)
        {
            refreshQueued = true;
            Dispatcher.UIThread.Post(() => { refreshQueued = false; RefreshView(); });
        }
    }

    private bool AffectsView(string? property) => property switch
    {
        nameof(Photo.IsSelected) => filter is "Selected" or "Unselected" || Sort == "Selection order",
        nameof(Photo.IsFavourite) => filter == "Favourites",
        nameof(Photo.Rating) => filter.Contains("stars", StringComparison.Ordinal) || Sort == "Rating",
        nameof(Photo.Category) => CurrentCategory is not null || Sort == "Category" || !string.IsNullOrWhiteSpace(Search),
        nameof(Photo.Tags) => true,
        nameof(Photo.SelectionOrder) => Sort == "Selection order",
        nameof(Photo.BestShotOverride) => true,
        _ => false
    };

    private static void TrimHistory(Stack<ReviewSnapshot[]> history)
    {
        if (history.Count <= 50 && history.Sum(frame => frame.Length) <= 100000) return;
        var keep = new List<ReviewSnapshot[]>(); int snapshots = 0;
        foreach (var frame in history)
        {
            if (keep.Count >= 50 || (keep.Count > 0 && snapshots + frame.Length > 100000)) break;
            keep.Add(frame); snapshots += frame.Length;
        }
        history.Clear(); foreach (var frame in keep.AsEnumerable().Reverse()) history.Push(frame);
    }

    public async Task FlushAsync()
    {
        await saveGate.WaitAsync();
        try
        {
            if (store is null || dirty.Count == 0) return;
            var pending = dirty.ToArray(); dirty.Clear();
            try { await Task.Run(() => store.SaveReviewAsync(pending)); SaveStatus = dirty.Count == 0 ? "Saved" : "Saving…"; }
            catch (Exception e) { foreach (var p in pending) dirty.Add(p); SaveStatus = "Save failed"; Status = $"Could not save: {e.Message}. Check free space and permissions."; }
        }
        finally { saveGate.Release(); }
    }

    public async Task SaveProjectCopyAsync(string path, bool overwrite = false)
    {
        await FlushAsync();
        if (store is null || dirty.Count > 0) throw new IOException("Save pending reviews before creating a project copy.");
        string destination = Path.GetFullPath(path);
        if (!Path.GetExtension(destination).Equals(".albumproject", StringComparison.OrdinalIgnoreCase)) throw new IOException("Use the .albumproject extension for a transferable project copy.");
        if (destination.Equals(store.FilePath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) throw new IOException("Choose a different path for the project copy; the current project is already autosaved.");
        ExportService.RejectSourceDestination(destination, all);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            await Task.Run(() => store.BackupAsync(temporary));
            File.Move(temporary, destination, overwrite);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        Preferences.Remember(destination); Status = "Saved transferable project copy to " + destination;
    }

    public async Task SaveAsAsync(string path)
    {
        await FlushAsync();
        if (store is null) { await OpenProjectAsync(path); return; }
        await Task.Run(() => store.BackupAsync(path)); await OpenProjectAsync(path);
    }

    [RelayCommand] private void SetFilter(string value) { filter = value; ViewTitle = value == "All photos" ? "All photographs" : value; RefreshView(); }
    [RelayCommand] private void Focus(Photo photo) => Current = photo;
    [RelayCommand] private void Cancel() { operation?.Cancel(); Status = "Cancelling…"; }
    [RelayCommand] private void Undo() => Restore(undo, redo);
    [RelayCommand] private void Redo() => Restore(redo, undo);
    private void Restore(Stack<ReviewSnapshot[]> from, Stack<ReviewSnapshot[]> to)
    {
        if (!from.TryPop(out var group)) return;
        to.Push(group.Select(s => ReviewSnapshot.Capture(s.Photo)).ToArray());
        suppressHistory = true;
        try { foreach (var s in group) { s.Apply(); last[s.Photo.Id] = ReviewSnapshot.Capture(s.Photo); } }
        finally { suppressHistory = false; }
        RefreshView();
    }
    public void Bulk(IEnumerable<Photo> photos, Action<Photo> action)
    {
        var items = photos.ToArray(); undo.Push(items.Select(ReviewSnapshot.Capture).ToArray()); TrimHistory(undo); redo.Clear(); suppressHistory = true;
        try { foreach (var p in items) action(p); } finally { suppressHistory = false; }
        RefreshView();
    }
    [RelayCommand] private void SelectVisible() => Bulk(Visible, p => p.IsSelected = true);
    [RelayCommand] private void DeselectVisible() => Bulk(Visible, p => p.IsSelected = false);
    [RelayCommand] private void InvertVisible() => Bulk(Visible, p => p.IsSelected = !p.IsSelected);
    [RelayCommand]
    private void ApplyCategory()
    {
        string category = CategoryInput.Trim(); if (category.Length == 0) return;
        var selected = all.Where(p => p.IsSelected).ToArray();
        if (selected.Length == 0 && Current is not null) selected = [Current];
        Bulk(selected, p => p.Category = category); Status = $"Assigned “{category}” to {selected.Length:N0} photographs.";
    }
    public int ChangeCategory(string name, string? replacement)
    {
        name = PhotoLabels.Category(name); string next = PhotoLabels.Category(replacement); if (replacement is not null && next.Length == 0) throw new ArgumentException("Type a category name.");
        var affected = all.Where(p => p.Category == name).ToArray(); var current = Current; bool filtered = CurrentCategory == name;
        if (filtered) CurrentCategory = null;
        Bulk(affected, p => p.Category = next);
        if (filtered && next.Length > 0) CurrentCategory = next;
        if (CategoryInput == name) CategoryInput = next;
        if (current is not null && Visible.Contains(current)) Current = current;
        Status = $"Category updated on {affected.Length:N0} photographs."; return affected.Length;
    }

    public void Navigate(int delta)
    {
        if (Visible.Count == 0) return;
        int index = Current is null ? -1 : Visible.IndexOf(Current);
        Current = Visible[Math.Clamp(index + delta, 0, Visible.Count - 1)];
    }
    public void ToggleCurrent() { if (Current is not null) Current.IsSelected = !Current.IsSelected; }
    public void ClearFolder() { CurrentFolder = null; CurrentCategory = null; TagFilter = null; RefreshView(); }
    public async Task<string> RemoveFolderAsync(PhotoFolderScope scope)
    {
        if (Busy || store is null) throw new InvalidOperationException("Finish the current task before removing a folder.");
        Busy = true;
        try
        {
            await FlushAsync(); if (dirty.Count > 0) throw new IOException("Save the pending review changes before removing a folder.");
            previewRequest?.Cancel(); string backup = await store.RemoveFolderAsync(scope);
            var removed = all.Where(scope.Contains).ToArray();
            foreach (var photo in removed) { photo.PropertyChanged -= PhotoChanged; all.Remove(photo); last.Remove(photo.Id); dirty.Remove(photo); }
            undo.Clear(); redo.Clear(); Drive.ClearPreviewCache();
            if (scope.RelativePath.Length == 0) { var source = Sources.FirstOrDefault(s => s.Id == scope.SourceId); if (source is not null) Sources.Remove(source); }
            CurrentFolder = scope.RelativePath.Length == 0 ? null : Folders.FirstOrDefault(f => f.SourceId == scope.SourceId && f.RelativePath.Length == 0);
            CurrentCategory = null; BuildFolders(); RefreshView();
            Status = $"Removed {removed.Length:N0} photographs from this project. Originals are unchanged. Backup: {backup}";
            return backup;
        }
        finally { Busy = false; }
    }

    public async Task PersistAnalysisAsync()
    {
        if (store is null) return;
        await Task.Run(() => store.UpsertPhotosAsync(all));
        foreach (var p in all) dirty.Add(p);
        await FlushAsync();
        OnPropertyChanged(nameof(Current));
    }

    public async Task RelocateCurrentSourceAsync(string newRoot)
    {
        if (store is null || CurrentFolder is null) throw new InvalidOperationException("Select a source or folder in the sidebar first.");
        string sourceId = CurrentFolder.SourceId;
        await FlushAsync(); if (dirty.Count > 0) throw new IOException("Save pending changes before relocating a source.");
        await Task.Run(() => store.RelocateSourceAsync(sourceId, newRoot));
        string project = store.FilePath; await OpenProjectAsync(project);
        Status = "Source location updated. Selections and categories were preserved.";
    }

    private void BuildFolders()
    {
        var selected = CurrentFolder;
        var previous = Folders.ToDictionary(f => (f.SourceId, f.RelativePath));
        var next = new List<FolderItem>();
        void Add(string source, string path, string label) => next.Add(previous.TryGetValue((source, path), out var old) && old.Label == label ? old : new(source, path, label));
        foreach (var source in Sources)
        {
            Add(source.Id, "", source.Name);
            var paths = new SortedSet<string>(NaturalComparer.Instance);
            foreach (var p in all.Where(p => p.SourceId == source.Id))
            {
                string folder = p.Folder;
                while (folder.Length > 0) { paths.Add(folder); int slash = folder.LastIndexOf('/'); folder = slash < 0 ? "" : folder[..slash]; }
            }
            foreach (var path in paths) Add(source.Id, path, new string(' ', 2 * (path.Count(c => c == '/') + 1)) + Path.GetFileName(path));
        }
        rebuildingFolders = true;
        try { Synchronize(Folders, next); }
        finally { rebuildingFolders = false; }
        if (selected is not null) CurrentFolder = next.FirstOrDefault(f => f.SourceId == selected.SourceId && f.RelativePath == selected.RelativePath)
            ?? next.FirstOrDefault(f => f.SourceId == selected.SourceId && f.RelativePath.Length == 0);
        OnPropertyChanged(nameof(ViewScope));
    }
    private void RefreshCategories()
    {
        var values = all.Select(p => p.Category).Where(c => c.Length > 0).Distinct().Order().ToArray();
        if (Categories.SequenceEqual(values)) return;
        Categories.Clear(); foreach (var c in values) Categories.Add(c);
    }
    public void RefreshView()
    {
        var tagNames = PhotoTags.Names(all); string? selectedTag = TagFilter;
        updatingTags = true;
        try
        {
            for (int i = 0; i < tagNames.Count; i++)
            {
                if (i < Tags.Count && Tags[i] == tagNames[i]) continue;
                int old = Tags.IndexOf(tagNames[i]); if (old >= 0) Tags.Move(old, i); else Tags.Insert(i, tagNames[i]);
            }
            while (Tags.Count > tagNames.Count) Tags.RemoveAt(Tags.Count - 1);
            TagFilter = selectedTag is null ? null : Tags.FirstOrDefault(t => PhotoTags.Key(t) == PhotoTags.Key(selectedTag));
        }
        finally { updatingTags = false; }
        OnPropertyChanged(nameof(HasTags));
        var markers = ThumbnailStatus.Calculate(all); duplicateIds = markers.Duplicates; bestChoiceIds = markers.BestChoices;
        IEnumerable<Photo> query = all;
        if (TagFilter is not null) query = query.Where(p => PhotoTags.Contains(p, TagFilter));
        if (CurrentFolder is { } folder) query = query.Where(new PhotoFolderScope(folder.SourceId, folder.RelativePath).Contains);
        if (CurrentCategory is not null) query = query.Where(p => PhotoTags.Key(p.Category) == PhotoTags.Key(CurrentCategory));
        if (!string.IsNullOrWhiteSpace(Search)) query = query.Where(p => $"{p.RelativePath} {p.Category} {p.Tags} {p.Camera}".Contains(Search, StringComparison.OrdinalIgnoreCase));
        query = filter switch
        {
            "Selected" => query.Where(p => p.IsSelected),
            "Unselected" => query.Where(p => !p.IsSelected),
            "Favourites" => query.Where(p => p.IsFavourite),
            "Rejected" => query.Where(p => !p.IsSelected),
            "1+ stars" => query.Where(p => p.Rating >= 1),
            "2+ stars" => query.Where(p => p.Rating >= 2),
            "3+ stars" => query.Where(p => p.Rating >= 3),
            "4+ stars" => query.Where(p => p.Rating >= 4),
            "5 stars" => query.Where(p => p.Rating == 5),
            "Duplicates" => query.Where(p => p.DuplicateGroup is not null),
            "Similar groups" => query.Where(p => p.SimilarGroup is not null),
            _ => query
        };
        query = Sort switch
        {
            "Capture date" => query.OrderBy(p => p.CaptureUtc ?? p.ModifiedUtc),
            "Modified date" => query.OrderBy(p => p.ModifiedUtc),
            "Size" => query.OrderBy(p => p.Size),
            "Rating" => query.OrderBy(p => p.Rating),
            "Selection order" => query.OrderBy(p => p.SelectionOrder),
            "Category" => query.OrderBy(p => p.Category),
            "Quality" => query.OrderBy(p => p.Quality),
            _ => query.OrderBy(p => p.Name, NaturalComparer.Instance)
        };
        if (Descending) query = query.Reverse();
        var next = query.ToArray(); int width = Math.Clamp(Columns, 2, 6);
        var focused = Current; int focusedIndex = focused is null ? -1 : Visible.IndexOf(focused);
        IsRefreshingView = true;
        try
        {
            Synchronize(Visible, next);
            int count = (next.Length + width - 1) / width;
            for (int i = 0; i < count; i++)
            {
                var photos = next.Skip(i * width).Take(width).ToArray();
                if (i < Rows.Count) { Rows[i].Columns = width; Synchronize(Rows[i].Photos, photos); }
                else Rows.Add(new(photos, width));
            }
            while (Rows.Count > count) Rows.RemoveAt(Rows.Count - 1);
            if (focused is not null && !Visible.Contains(focused)) Current = Visible.Count == 0 ? null : Visible[Math.Clamp(focusedIndex, 0, Visible.Count - 1)];
        }
        finally { IsRefreshingView = false; }
        RefreshCategories(); UpdateCounts(); OnPropertyChanged(nameof(IsEmpty));
        ViewRefreshed?.Invoke();
    }

    private static void Synchronize<T>(ObservableCollection<T> items, IReadOnlyList<T> next) where T : class
    {
        if (items.SequenceEqual(next)) return;
        var retained = next.ToHashSet();
        for (int i = items.Count - 1; i >= 0; i--) if (!retained.Contains(items[i])) items.RemoveAt(i);
        for (int i = 0; i < next.Count; i++)
        {
            if (i >= items.Count) { items.Add(next[i]); continue; }
            if (ReferenceEquals(items[i], next[i])) continue;
            int old = items.IndexOf(next[i]);
            if (old >= 0) items.Move(old, i); else items.Insert(i, next[i]);
        }
        while (items.Count > next.Count) items.RemoveAt(items.Count - 1);
    }
    public bool IsEmpty => Visible.Count == 0;
    private void UpdateCounts()
    {
        int selected = all.Count(p => p.IsSelected);
        Counts = $"{all.Count:N0} photographs  ·  {Visible.Count:N0} visible";
        SelectionSummary = $"{selected:N0} selected  ·  {all.Where(p => p.IsSelected).Sum(p => p.Size) / 1048576d:N1} MB";
    }

    private async void LoadPreview(Photo? p)
    {
        previewRequest?.Cancel(); previewRequest?.Dispose(); previewRequest = new(); var ct = previewRequest.Token;
        var oldPreview = Preview; Preview = null; PreviewChanged?.Invoke(); oldPreview?.Dispose();
        if (p is null) { PreviewStatus = "Select a photograph to inspect it"; return; }
        PreviewStatus = "Loading preview…";
        try
        {
            int edge = PreviewEdge;
            if (p.DriveId is not null && !Drive.HasCachedPreview(p, edge))
            {
                try
                {
                    var thumbnailBytes = await Drive.ThumbnailAsync(p, ct); ct.ThrowIfCancellationRequested();
                    Preview = new Bitmap(new MemoryStream(thumbnailBytes)); PreviewChanged?.Invoke();
                    PreviewStatus = "Loading sharper preview…";
                }
                catch (Exception e) when (e is not OperationCanceledException) { /* Original download can still succeed without a thumbnail. */ }
            }
            byte[] bytes = p.DriveId is null ? await Images.PreviewAsync(p, edge, ct) : await Drive.PreviewAsync(p, Images, ct, edge);
            ct.ThrowIfCancellationRequested(); var bitmap = new Bitmap(new MemoryStream(bytes));
            var previous = Preview; Preview = bitmap; PreviewChanged?.Invoke(); previous?.Dispose();
            PreviewStatus = p.Summary + (Preferences.HdPreview ? " · HD preview" : " · Standard preview");
            PrefetchAdjacent();
            if (p.DriveId is not null && Current == p)
            {
                OnPropertyChanged(nameof(Current));
                if (store is not null) await store.SaveImageDimensionsAsync(p);
            }
            if (p.DriveId is null && p.Width == 0)
            {
                await Task.Run(() =>
                {
                    using var stream = File.OpenRead(p.Path); using var codec = SkiaSharp.SKCodec.Create(stream);
                    if (codec is not null) { p.Width = codec.Info.Width; p.Height = codec.Info.Height; }
                    LocalPhotoSource.ReadMetadata(p);
                }, ct);
                if (Current == p) { PreviewStatus = p.Summary + (Preferences.HdPreview ? " · HD preview" : " · Standard preview"); OnPropertyChanged(nameof(Current)); }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (!ct.IsCancellationRequested) PreviewStatus = $"Preview unavailable: {e.Message}"; }
    }

    public async Task RunAsync(string label, Func<CancellationToken, Task> task)
    {
        if (Busy) { Status = "Wait for the current task or cancel it first."; return; }
        Busy = true; operation = new(); Status = label + "…";
        try { await task(operation.Token); }
        catch (OperationCanceledException) { Status = label + " cancelled. Originals are unchanged."; }
        catch (Exception e) { Status = $"{label}: {e.Message}"; }
        finally { Busy = false; operation.Dispose(); operation = null; }
    }

    [RelayCommand]
    private async Task FindDuplicatesAsync() => await RunAsync("Finding exact duplicates", async ct =>
    {
        var groups = await Task.Run(() => new DuplicateFinder().FindAsync(all, new Progress<ExportProgress>(p => Status = $"Hashing {p.Completed}/{p.Total}: {p.File}"), ct, Drive), ct);
        foreach (var p in all) dirty.Add(p); await FlushAsync();
        RefreshView();
        Status = $"{groups.Count:N0} identical-copy groups. One Best choice is marked per group. No files changed.";
    });

    public async ValueTask DisposeAsync()
    {
        autosave.Stop(); searchTimer.Stop(); operation?.Cancel(); previewRequest?.Cancel();
        adjacentPreloading = false; Drive.ClearPreviewCache();
        await FlushAsync(); if (store is not null) await store.DisposeAsync(); Preview?.Dispose(); Preferences.Save();
    }
}
