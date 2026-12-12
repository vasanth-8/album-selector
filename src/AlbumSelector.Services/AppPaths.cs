namespace AlbumSelector.Services;

public static class AppPaths
{
    public static string Data { get; } = Create(Environment.GetEnvironmentVariable("ALBUMSELECTOR_DATA") ?? (OperatingSystem.IsMacOS()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "AlbumSelector")
        : OperatingSystem.IsLinux() ? Path.Combine(Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share"), "AlbumSelector")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlbumSelector")));
    public static string Cache { get; } = Create(Environment.GetEnvironmentVariable("ALBUMSELECTOR_DATA") is not null
        ? Path.Combine(Data, "Cache") : OperatingSystem.IsMacOS()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Caches", "AlbumSelector")
        : OperatingSystem.IsLinux() ? Path.Combine(Environment.GetEnvironmentVariable("XDG_CACHE_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache"), "AlbumSelector")
        : Path.Combine(Data, "Cache"));
    private static string Create(string path) { Directory.CreateDirectory(path); return path; }
    // Native mobile sandboxes may be reached through OS-owned aliases (/data/user/0 or /var).
    // Resolve only app-private staging directories; user export destinations retain strict link checks.
    public static string PhysicalDirectory(string directory)
    {
        string full = Path.GetFullPath(directory), current = Path.GetPathRoot(full)!;
        foreach (var segment in full[current.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            var info = new DirectoryInfo(Path.Combine(current, segment));
            current = info.ResolveLinkTarget(true)?.FullName ?? info.FullName;
        }
        return current;
    }
}
