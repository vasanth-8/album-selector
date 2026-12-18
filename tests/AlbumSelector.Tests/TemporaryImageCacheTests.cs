using AlbumSelector.Services;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class TemporaryImageCacheTests
{
    [Fact]
    public void SessionLivesUnderTemporaryRootAndDisposeClearsOnlyItsFiles()
    {
        using var files = new TestFolder();
        var project = files.File("project.db"); File.WriteAllText(project, "reviews");
        var cache = new TemporaryImageCache(files.Path);
        Assert.StartsWith(Path.Combine(files.Path, "AlbumSelector", "Cache") + Path.DirectorySeparatorChar, cache.DirectoryPath);
        var nested = Path.Combine(cache.DirectoryPath, "mobile-thumbs"); Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "image.jpg"), "cached");
        File.WriteAllText(Path.Combine(cache.DirectoryPath, "drive-preview.download"), "temporary original");
        cache.Dispose(); cache.Dispose();
        Assert.False(Directory.Exists(cache.DirectoryPath)); Assert.Equal("reviews", File.ReadAllText(project));
    }

    [Fact]
    public void StartingOrClosingAnotherInstancePreservesLiveCache()
    {
        using var files = new TestFolder(); using var first = new TemporaryImageCache(files.Path);
        var image = Path.Combine(first.DirectoryPath, "image.jpg"); File.WriteAllText(image, "live");
        using (var second = new TemporaryImageCache(files.Path))
        {
            Assert.NotEqual(first.DirectoryPath, second.DirectoryPath); Assert.True(File.Exists(image));
        }
        Assert.Equal("live", File.ReadAllText(image));
    }

    [Fact]
    public void StartupRemovesAbandonedSessionButPreservesOtherDirectories()
    {
        using var files = new TestFolder(); var root = files.File("AlbumSelector/Cache");
        var stale = Path.Combine(root, "session-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(stale);
        File.WriteAllText(Path.Combine(stale, ".lease"), ""); File.WriteAllText(Path.Combine(stale, "image.jpg"), "stale");
        var other = Path.Combine(root, "unrelated"); Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "original.jpg"), "original");
        using var current = new TemporaryImageCache(files.Path);
        Assert.False(Directory.Exists(stale)); Assert.Equal("original", File.ReadAllText(Path.Combine(other, "original.jpg")));
    }

    [Fact]
    public void LegacyCleanupRecognizesOnlyGeneratedImages()
    {
        using var files = new TestFolder(); var legacy = files.File("Cache"); Directory.CreateDirectory(legacy);
        var generated = Path.Combine(legacy, new string('A', 64) + ".jpg"); File.WriteAllText(generated, "cached");
        var original = Path.Combine(legacy, "photo.jpg"); File.WriteAllText(original, "original");
        var project = Path.Combine(legacy, "project.db"); File.WriteAllText(project, "reviews");
        TemporaryImageCache.ClearLegacyImages(legacy);
        Assert.False(File.Exists(generated)); Assert.Equal("original", File.ReadAllText(original)); Assert.True(File.Exists(project));
    }

    [Fact]
    public void MobileBackgroundClearsImagesButPreservesShareStagingAndSession()
    {
        using var files = new TestFolder(); using var cache = new TemporaryImageCache(files.Path);
        var nested = Path.Combine(cache.DirectoryPath, "mobile-preview"); Directory.CreateDirectory(nested);
        var image = Path.Combine(nested, new string('B', 64) + ".jpg"); File.WriteAllText(image, "cached");
        var share = Path.Combine(cache.DirectoryPath, "share.zip"); File.WriteAllText(share, "export");
        cache.ClearImages(); Assert.False(File.Exists(image)); Assert.Equal("export", File.ReadAllText(share));
        File.WriteAllText(image, "regenerated"); Assert.True(File.Exists(image));
    }
}
