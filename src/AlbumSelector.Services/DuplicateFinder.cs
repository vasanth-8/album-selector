using AlbumSelector.Core;
using System.Security.Cryptography;

namespace AlbumSelector.Services;

public sealed class DuplicateFinder
{
    public async Task<IReadOnlyList<DuplicateGroup>> FindAsync(IEnumerable<Photo> photos, IProgress<ExportProgress>? progress = null, CancellationToken ct = default, IPhotoSource? remote = null)
    {
        var candidates = photos.Where(p => p.DriveId is null || remote is not null).GroupBy(p => p.Size).Where(g => g.Count() > 1).SelectMany(g => g).ToArray();
        int done = 0;
        foreach (var p in candidates)
        {
            ct.ThrowIfCancellationRequested();
            if (p.DriveId is not null)
            {
                if (p.ContentHash is null) { await using var input = await remote!.OpenOriginalAsync(p, ct); p.ContentHash = Convert.ToHexString(await SHA256.HashDataAsync(input, ct)); }
                progress?.Report(new(++done, candidates.Length, p.Name)); continue;
            }
            var info = new FileInfo(p.Path);
            if (!info.Exists) continue;
            if (p.ContentHash is null || p.Size != info.Length || p.ModifiedUtc != info.LastWriteTimeUtc)
            {
                using var input = new FileStream(p.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, FileOptions.Asynchronous | FileOptions.SequentialScan);
                p.ContentHash = Convert.ToHexString(await SHA256.HashDataAsync(input, ct));
            }
            progress?.Report(new(++done, candidates.Length, p.Name));
        }
        foreach (var p in photos) p.DuplicateGroup = null;
        var groups = candidates.Where(p => p.ContentHash is not null).GroupBy(p => p.ContentHash!).Where(g => g.Count() > 1)
            .Select(g => new DuplicateGroup(g.Key, g.ToArray())).ToArray();
        foreach (var g in groups) foreach (var p in g.Photos) p.DuplicateGroup = g.Hash;
        return groups;
    }
}
