using AlbumSelector.Core;

namespace AlbumSelector.Services;

public sealed class RemotePhotoStaging : IAsyncDisposable
{
    public string Path { get; } = System.IO.Path.Combine(AppPaths.Cache, "remote-work-" + Guid.NewGuid().ToString("N"));
    private RemotePhotoStaging() { }
    public static async Task<RemotePhotoStaging> CreateAsync(Photo photo, IPhotoSource source, CancellationToken ct)
    {
        var staging = new RemotePhotoStaging();
        try
        {
            await using var input = await source.OpenOriginalAsync(photo, ct);
            await using var output = new FileStream(staging.Path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
            byte[] buffer = new byte[81920]; long total = 0; int count;
            while ((count = await input.ReadAsync(buffer, ct)) > 0)
            { total += count; if (total > 256L * 1024 * 1024) throw new IOException("Photograph exceeds the 256 MB processing limit."); await output.WriteAsync(buffer.AsMemory(0, count), ct); }
            return staging;
        }
        catch { await staging.DisposeAsync(); throw; }
    }
    public ValueTask DisposeAsync() { if (File.Exists(Path)) File.Delete(Path); return ValueTask.CompletedTask; }
}
