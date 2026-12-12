using AlbumSelector.Core;
using System.Security.Cryptography;

namespace AlbumSelector.Services;

/// <summary>Materializes granted streams into private durable storage. Never opens a content URI as a path.</summary>
public sealed class StreamPhotoImporter(string directory, long maximumBytes = 2L * 1024 * 1024 * 1024)
{
    public async Task<Photo> ImportAsync(PhotoReference reference, Func<CancellationToken, Task<Stream>> open,
        CancellationToken ct = default)
    {
        if (reference.Length > maximumBytes) throw new IOException("Photograph exceeds the import size limit.");
        string extension = Path.GetExtension(reference.DisplayName).ToLowerInvariant();
        if (!LocalPhotoSource.Extensions.Contains(extension)) throw new NotSupportedException("Unsupported photograph extension.");
        Directory.CreateDirectory(directory);
        string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".partial");
        try
        {
            await using var input = await open(ct);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long size = 0;
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                var buffer = new byte[65536];
                int read;
                while ((read = await input.ReadAsync(buffer, ct)) != 0)
                {
                    size += read;
                    if (size > maximumBytes) throw new IOException("Photograph exceeds the import size limit.");
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                }
                await output.FlushAsync(ct);
            }
            ct.ThrowIfCancellationRequested();
            string id = Convert.ToHexString(hash.GetHashAndReset());
            string target = Path.Combine(directory, id + extension);
            bool verified = false;
            if (File.Exists(target))
            {
                await using var existing = File.OpenRead(target);
                verified = Convert.ToHexString(await SHA256.HashDataAsync(existing, ct)) == id;
            }
            if (!verified) File.Move(temp, target, true);
            return new Photo
            {
                Id = id,
                SourceId = "mobile-imports",
                SourceName = "Imported photographs",
                Path = target,
                RelativePath = id[..12] + "/" + Path.GetFileName(reference.DisplayName.Replace('\\', '/')),
                Size = size,
                ContentHash = id,
                ModifiedUtc = File.GetLastWriteTimeUtc(target)
            };
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
