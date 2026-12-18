using CommunityToolkit.Mvvm.ComponentModel;
using System.Text.Json.Serialization;

namespace AlbumSelector.Core;

public sealed partial class Photo : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string SourceId { get; set; } = "";
    public string SourceName { get; set; } = "";
    public string Path { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string Name { get { string path = RelativePath.Replace('\\', '/'); return path[(path.LastIndexOf('/') + 1)..]; } }
    public string Folder { get { string path = RelativePath.Replace('\\', '/'); int slash = path.LastIndexOf('/'); return slash < 0 ? "" : path[..slash]; } }
    public string Extension => System.IO.Path.GetExtension(Name).ToLowerInvariant();
    public long Size { get; set; }
    public DateTime ModifiedUtc { get; set; }
    public DateTime? CaptureUtc { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string Camera { get; set; } = "";
    public string? ContentHash { get; set; }
    public string? DriveId { get; set; }
    public string? ResourceKey { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string? DuplicateGroup { get; set; }
    public string? SimilarGroup { get; set; }
    public double? Quality { get; set; }
    public string AnalysisReason { get; set; } = "";
    public string AnalysisJson { get; set; } = "";
    public void NotifyAnalysisChanged() { OnPropertyChanged(nameof(Quality)); OnPropertyChanged(nameof(AnalysisReason)); OnPropertyChanged(nameof(SimilarGroup)); OnPropertyChanged(nameof(DuplicateGroup)); OnPropertyChanged(nameof(Summary)); }
    [ObservableProperty] private bool bestShotOverride;
    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private bool isFavourite;
    [ObservableProperty] private bool isRejected;
    [ObservableProperty] private int rating;
    private string category = "";
    public string Category { get => category; set => SetProperty(ref category, PhotoLabels.Category(value)); }
    private string tags = "";
    public string Tags { get => tags; set => SetProperty(ref tags, PhotoLabels.Title(value)); }
    [ObservableProperty] private string colour = "";
    [ObservableProperty] private long selectionOrder;
    [JsonIgnore] public string Summary => (Width > 0 && Height > 0 ? $"{Width:N0} × {Height:N0}" : "Resolution not loaded") + $"  ·  {Size / 1048576d:0.0} MB";
    [JsonIgnore] public string RatingText => new('★', Rating);
}

public sealed record PhotoSource(string Id, string Name, string Location, string Kind = "local");
public enum CategoryMode { Hierarchy, FirstLevel, FirstTwoLevels, Depth, Flat, Manual, JoinedFolders, CaptureDate, Rating, Colour, Source, ParentFolder }
public sealed record CategoryOptions(CategoryMode Mode = CategoryMode.Hierarchy, int Depth = 2, string Separator = " - ");
public sealed record ExportProgress(int Completed, int Total, string File);
public sealed record ExportEntry(string PhotoId, string Destination, string Status, string? Error = null);
public sealed record DuplicateGroup(string Hash, IReadOnlyList<Photo> Photos);

public interface IPhotoSource
{
    IAsyncEnumerable<Photo> ScanAsync(PhotoSource source, CancellationToken cancellationToken = default);
    Task<Stream> OpenOriginalAsync(Photo photo, CancellationToken cancellationToken = default);
}

public interface IProjectStore : IAsyncDisposable
{
    string FilePath { get; }
    Task InitialiseAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Photo>> ReadPhotosAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PhotoSource>> ReadSourcesAsync(CancellationToken cancellationToken = default);
    Task AddSourceAsync(PhotoSource source, CancellationToken cancellationToken = default);
    Task UpsertPhotosAsync(IEnumerable<Photo> photos, CancellationToken cancellationToken = default);
    Task SaveReviewAsync(IEnumerable<Photo> photos, CancellationToken cancellationToken = default);
    Task BackupAsync(string destination, CancellationToken cancellationToken = default);
}
