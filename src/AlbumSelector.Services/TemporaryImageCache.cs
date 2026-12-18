namespace AlbumSelector.Services;

/// <summary>Owns disposable files for one process; never shares a live process's cache.</summary>
public sealed class TemporaryImageCache : IDisposable
{
    private FileStream? lease;
    private readonly object sync = new();
    public string DirectoryPath { get; }

    public TemporaryImageCache(string temporaryDirectory)
    {
        var root = Path.GetFullPath(Path.Combine(temporaryDirectory, "AlbumSelector", "Cache"));
        Directory.CreateDirectory(root);
        // A lock file distinguishes crashed sessions from other running app instances.
        foreach (var directory in Directory.EnumerateDirectories(root, "session-*"))
        {
            if (!Guid.TryParseExact(Path.GetFileName(directory)[8..], "N", out _)) continue;
            try
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
                using (var abandoned = new FileStream(Path.Combine(directory, ".lease"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    DeleteContents(directory);
                File.Delete(Path.Combine(directory, ".lease"));
                Directory.Delete(directory);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        DirectoryPath = Path.Combine(root, "session-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
        lease = new FileStream(Path.Combine(DirectoryPath, ".lease"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
    }

    // Only recognizable generated JPEGs are removed from a legacy shared directory.
    // Leave other files and directories alone; an older app could still be running.
    public static void ClearLegacyImages(string directory)
    {
        foreach (var path in new[] { directory, Path.Combine(directory, "mobile-thumbs"), Path.Combine(directory, "mobile-preview") })
        {
            try
            {
                if (!Directory.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
                foreach (var file in Directory.EnumerateFiles(path, "*.jpg"))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (name.Length != 64 || !name.All(Uri.IsHexDigit)) continue;
                    try { File.Delete(file); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // On mobile, backgrounding may be the last lifecycle callback. Keep export/share
    // staging files intact and remove only disposable generated image bytes here.
    public void ClearImages()
    {
        lock (sync)
        {
            if (lease is not null) ClearLegacyImages(DirectoryPath);
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (lease is null) return;
            try { DeleteContents(DirectoryPath); }
            finally { lease.Dispose(); lease = null; }
            try { File.Delete(Path.Combine(DirectoryPath, ".lease")); Directory.Delete(DirectoryPath); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void DeleteContents(string directory)
    {
        // Each recursion stays inside the session. Do not follow symbolic links.
        try
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(directory))
            {
                if (Path.GetFileName(path) == ".lease") continue;
                try
                {
                    var attributes = File.GetAttributes(path);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if ((attributes & FileAttributes.Directory) != 0) { DeleteContents(path); Directory.Delete(path); }
                    else File.Delete(path);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
