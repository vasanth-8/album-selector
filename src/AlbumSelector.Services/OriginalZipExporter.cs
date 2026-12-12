using AlbumSelector.Core;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace AlbumSelector.Services;

public static class OriginalZipExporter
{
    public static async Task ExportAsync(Stream output, IReadOnlyList<Photo> photos, IPhotoSource source,
        CategoryOptions options, CancellationToken ct = default)
    {
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, true);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var summary = new List<object>(); var buffer = new byte[65536];
        foreach (var photo in photos)
        {
            ct.ThrowIfCancellationRequested();
            string category = CategoryMapper.Map(photo, options);
            string name = CategoryMapper.SafeSegment(photo.Name), stem = Path.GetFileNameWithoutExtension(name), extension = Path.GetExtension(name);
            string Prefix(string file) => "Photos/" + (category.Length > 0 ? category + "/" : "") + file;
            string path = Prefix(name); int suffix = 2;
            while (!names.Add(path)) path = Prefix($"{stem} ({suffix++}){extension}");
            var entry = zip.CreateEntry(path, CompressionLevel.NoCompression);
            await using var input = await source.OpenOriginalAsync(photo, ct);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); long size = 0;
            await using (var destination = entry.Open())
            {
                int read;
                while ((read = await input.ReadAsync(buffer, ct)) > 0)
                { hash.AppendData(buffer, 0, read); size += read; await destination.WriteAsync(buffer.AsMemory(0, read), ct); }
            }
            if (photo.Size > 0 && photo.Size != size) throw new IOException("Source changed during export: " + photo.Name);
            summary.Add(new { photo.Id, filename = path, bytes = size, sha256 = Convert.ToHexString(hash.GetHashAndReset()) });
        }
        await using var manifest = zip.CreateEntry("Export-summary.json").Open();
        await JsonSerializer.SerializeAsync(manifest, new { schema = 1, photographs = summary }, cancellationToken: ct);
    }
}
