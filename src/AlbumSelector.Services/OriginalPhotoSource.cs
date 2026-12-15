using AlbumSelector.Core;

namespace AlbumSelector.Services;

public sealed class OriginalPhotoSource(GoogleDriveService drive) : IPhotoSource
{
    public IAsyncEnumerable<Photo> ScanAsync(PhotoSource source, CancellationToken cancellationToken = default) => source.Kind.StartsWith("drive", StringComparison.Ordinal) ? drive.ScanAsync(source, cancellationToken) : new LocalPhotoSource().ScanAsync(source, cancellationToken);
    public Task<Stream> OpenOriginalAsync(Photo photo, CancellationToken cancellationToken = default) => photo.DriveId is null ? Task.FromResult<Stream>(File.OpenRead(photo.Path)) : drive.OpenOriginalAsync(photo, cancellationToken);
}
