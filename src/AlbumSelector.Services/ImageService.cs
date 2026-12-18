using AlbumSelector.Core;
using SkiaSharp;
using System.Security.Cryptography;
using System.Text;

namespace AlbumSelector.Services;

public sealed class ImageService
{
    private readonly SemaphoreSlim workers;
    private readonly string cache;
    private long cacheWrites;
    private readonly object cleanupLock = new();
    private DateTime nextCleanupUtc;
    public const long DiskCacheLimit = 1024L * 1024 * 1024;
    public static readonly TimeSpan CacheLifetime = TimeSpan.FromDays(30);
    private readonly SemaphoreSlim previewWorker = new(1, 1);
    public const long MaximumPixels = 200_000_000;
    public ImageService(string cacheDirectory, int workerCount = 2)
    {
        cache = cacheDirectory;
        Directory.CreateDirectory(cache);
        workers = new(Math.Clamp(workerCount, 1, 8));
        MaintainDiskCache();
    }

    public async Task<byte[]> ThumbnailAsync(Photo photo, int edge = 360, CancellationToken ct = default)
    {
        edge = Math.Clamp(edge, 80, 2048);
        return await GenerateAsync(photo, edge, 85, "v2", ct);
    }

    public async Task<byte[]> PreviewAsync(Photo photo, int edge, CancellationToken ct = default)
    {
        await previewWorker.WaitAsync(ct);
        try { return await GenerateAsync(photo, Math.Clamp(edge, 80, PreviewQuality.HdEdge), edge > 2048 ? 95 : 88, "preview-v1", ct); }
        finally { previewWorker.Release(); }
    }

    private async Task<byte[]> GenerateAsync(Photo photo, int edge, int quality, string kind, CancellationToken ct)
    {
        await Task.Run(MaintainDiskCache, ct);
        string identity = $"{kind}:{photo.SourceId}:{photo.Id}:{photo.Size}:{photo.ModifiedUtc.Ticks}:{edge}:{photo.ContentHash}" + (kind == "v2" ? "" : $":{quality}");
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        var path = Path.Combine(cache, key + ".jpg");
        if (File.Exists(path)) return await File.ReadAllBytesAsync(path, ct);
        await workers.WaitAsync(ct);
        try
        {
            if (File.Exists(path)) return await File.ReadAllBytesAsync(path, ct);
            var bytes = await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                using var bitmap = Decode(photo.Path, edge);
                using var image = SKImage.FromBitmap(bitmap);
                using var data = image.Encode(SKEncodedImageFormat.Jpeg, quality);
                return data.ToArray();
            }, ct);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { await File.WriteAllBytesAsync(temp, bytes, ct); File.Move(temp, path, true); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            if (kind == "preview-v1") await Task.Run(() => TrimDiskCache(DiskCacheLimit), ct);
            else if (Interlocked.Increment(ref cacheWrites) % 100 == 0) TrimDiskCache(DiskCacheLimit);
            return bytes;
        }
        finally { workers.Release(); }
    }

    public static SKBitmap Decode(string file, int edge)
    {
        using var stream = File.OpenRead(file);
        using var codec = SKCodec.Create(stream) ?? throw new NotSupportedException("This image is corrupt or its codec is unavailable.");
        if ((long)codec.Info.Width * codec.Info.Height > MaximumPixels || codec.Info.Width <= 0 || codec.Info.Height <= 0)
            throw new NotSupportedException("Image exceeds the safe decoding limit of 200 megapixels.");
        var ratio = Math.Min(1f, edge / (float)Math.Max(codec.Info.Width, codec.Info.Height));
        var scaled = codec.GetScaledDimensions(ratio);
        var info = new SKImageInfo(scaled.Width, scaled.Height, SKColorType.Bgra8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        using var raw = new SKBitmap(info);
        var result = codec.GetPixels(info, raw.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) throw new NotSupportedException("The image cannot be decoded by the installed codec.");
        bool swap = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        int w = raw.Width, h = raw.Height;
        int ow = swap ? h : w, oh = swap ? w : h;
        var finalScale = Math.Min(1f, edge / (float)Math.Max(ow, oh));
        var output = new SKBitmap(Math.Max(1, (int)(ow * finalScale)), Math.Max(1, (int)(oh * finalScale)), SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(output);
        canvas.Scale(finalScale);
        switch (codec.EncodedOrigin)
        {
            case SKEncodedOrigin.TopRight: canvas.Translate(w, 0); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.BottomRight: canvas.Translate(w, h); canvas.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: canvas.Translate(0, h); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: canvas.Translate(h, 0); canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.Translate(h, w); canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: canvas.Translate(0, w); canvas.RotateDegrees(-90); break;
        }
        canvas.DrawBitmap(raw, 0, 0);
        return output;
    }

    private void MaintainDiskCache()
    {
        lock (cleanupLock)
        {
            if (DateTime.UtcNow < nextCleanupUtc) return;
            TrimDiskCache(DiskCacheLimit);
            nextCleanupUtc = DateTime.UtcNow.AddHours(1);
        }
    }

    public void TrimDiskCache(long limit)
    {
        lock (cleanupLock)
        {
            // Only generated JPEGs in this cache directory are disposable.
            // Never recurse into projects, imports or original photographs.
            try
            {
                var files = new DirectoryInfo(cache).EnumerateFiles("*.jpg").OrderBy(f => f.LastWriteTimeUtc).ToArray();
                long total = files.Sum(f => f.Length);
                var cutoff = DateTime.UtcNow - CacheLifetime;
                foreach (var file in files)
                {
                    if (total <= limit && file.LastWriteTimeUtc >= cutoff) continue;
                    try { long size = file.Length; file.Delete(); total -= size; }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
