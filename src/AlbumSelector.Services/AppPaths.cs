namespace AlbumSelector.Services;

public static class AppPaths
{
    public static string Data { get; } = Create(Environment.GetEnvironmentVariable("ALBUMSELECTOR_DATA") ?? (OperatingSystem.IsMacOS()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "AlbumSelector")
        : OperatingSystem.IsLinux() ? Path.Combine(Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share"), "AlbumSelector")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlbumSelector")));
    public static string Cache { get; } = Create(OperatingSystem.IsMacOS()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Caches", "AlbumSelector")
        : OperatingSystem.IsLinux() ? Path.Combine(Environment.GetEnvironmentVariable("XDG_CACHE_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache"), "AlbumSelector")
        : Path.Combine(Data, "Cache"));
    private static string Create(string path) { Directory.CreateDirectory(path); return path; }
}
