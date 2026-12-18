using AlbumSelector.Services;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class CacheCleanupTests
{
    [Fact]
    public void OpeningCacheExpiresOldImagesAndPreservesOtherFiles()
    {
        using var folder = new TestFolder();
        var cache = folder.File("cache"); Directory.CreateDirectory(cache);
        var old = Path.Combine(cache, "old.jpg"); File.WriteAllText(old, "cached");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-31));
        var recent = Path.Combine(cache, "recent.jpg"); File.WriteAllText(recent, "cached");
        var project = Path.Combine(cache, "project.db"); File.WriteAllText(project, "reviews");
        var nested = Path.Combine(cache, "imports"); Directory.CreateDirectory(nested);
        var original = Path.Combine(nested, "original.jpg"); File.WriteAllText(original, "original");
        File.SetLastWriteTimeUtc(original, DateTime.UtcNow.AddDays(-31));
        _ = new ImageService(cache);
        Assert.False(File.Exists(old)); Assert.True(File.Exists(recent));
        Assert.Equal("reviews", File.ReadAllText(project)); Assert.Equal("original", File.ReadAllText(original));
    }

    [Fact]
    public async Task ExpiredThumbnailRegeneratesWithoutModifyingOriginal()
    {
        using var folder = new TestFolder(); var photo = folder.Image();
        var original = File.ReadAllBytes(photo.Path); var cache = folder.File("cache");
        var images = new ImageService(cache); var expected = await images.ThumbnailAsync(photo, 80);
        var cached = Assert.Single(Directory.GetFiles(cache, "*.jpg"));
        File.SetLastWriteTimeUtc(cached, DateTime.UtcNow.AddDays(-31));
        images.TrimDiskCache(ImageService.DiskCacheLimit);
        Assert.False(File.Exists(cached));
        Assert.Equal(expected, await images.ThumbnailAsync(photo, 80));
        Assert.Equal(original, File.ReadAllBytes(photo.Path));
    }

    [Fact]
    public void SizeCleanupRemovesOldestFirst()
    {
        using var folder = new TestFolder(); var cache = folder.File("cache"); Directory.CreateDirectory(cache);
        var oldest = Path.Combine(cache, "first.jpg"); File.WriteAllBytes(oldest, new byte[10]);
        File.SetLastWriteTimeUtc(oldest, DateTime.UtcNow.AddDays(-2));
        var newest = Path.Combine(cache, "second.jpg"); File.WriteAllBytes(newest, new byte[10]);
        var images = new ImageService(cache); images.TrimDiskCache(10);
        Assert.False(File.Exists(oldest)); Assert.True(File.Exists(newest));
    }
}
