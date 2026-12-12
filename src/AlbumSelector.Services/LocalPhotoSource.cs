using AlbumSelector.Core;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace AlbumSelector.Services;

public sealed class LocalPhotoSource : IPhotoSource
{
    public static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".webp", ".tiff", ".tif", ".bmp", ".gif", ".heic", ".heif", ".avif" };
    public List<string> Warnings { get; } = [];

    public async IAsyncEnumerable<Photo> ScanAsync(PhotoSource source, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!System.IO.Directory.Exists(source.Location)) throw new DirectoryNotFoundException("This source is unavailable. Reconnect the drive or relocate its folder.");
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System, ReturnSpecialDirectories = false };
        int count = 0;
        foreach (var file in System.IO.Directory.EnumerateFiles(source.Location, "*", options))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Extensions.Contains(Path.GetExtension(file))) continue;
            Photo? photo = null;
            try
            {
                var info = new FileInfo(file);
                var relative = Path.GetRelativePath(source.Location, file).Replace('\\', '/');
                photo = new Photo
                {
                    Id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.Id + ":" + relative))),
                    SourceId = source.Id,
                    SourceName = source.Name,
                    Path = file,
                    RelativePath = relative,
                    Size = info.Length,
                    ModifiedUtc = info.LastWriteTimeUtc
                };
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Warnings.Add($"{Path.GetFileName(file)}: unavailable"); }
            if (photo is not null) yield return photo;
            if (++count % 100 == 0) await Task.Yield();
        }
    }

    public static void ReadMetadata(Photo photo)
    {
        try
        {
            var directories = ImageMetadataReader.ReadMetadata(photo.Path);
            var exif = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
            if (exif?.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var date) == true) photo.CaptureUtc = date;
            var ifd = directories.OfType<ExifIfd0Directory>().FirstOrDefault();
            photo.Camera = ifd?.GetDescription(ExifDirectoryBase.TagModel) ?? "";
        }
        catch (Exception e) when (e is ImageProcessingException or IOException or UnauthorizedAccessException or ArgumentException) { }
    }

    public Task<Stream> OpenOriginalAsync(Photo photo, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream>(new FileStream(photo.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, FileOptions.Asynchronous | FileOptions.SequentialScan));
}
