using System.Text.Json;

namespace AlbumSelector.Services;

public sealed record RecentProjectEntry(string Path, string Label, bool IsCurrent);

public sealed class RecentProjectHistory(string directory)
{
    private string HistoryPath => Path.Combine(directory, "recent-projects.json");
    private static StringComparer Comparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private IReadOnlyList<string> Read()
    {
        try
        {
            if (File.Exists(HistoryPath) && new FileInfo(HistoryPath).Length <= 65536)
                return (JsonSerializer.Deserialize<string[]>(File.ReadAllText(HistoryPath)) ?? []).Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        return [];
    }
    public void Remember(string path)
    {
        path = Path.GetFullPath(path); string temporary = HistoryPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            var paths = new[] { path }.Concat(Read()).Distinct(Comparer).Take(20).ToArray();
            File.WriteAllText(temporary, JsonSerializer.Serialize(paths)); File.Move(temporary, HistoryPath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        finally { try { if (File.Exists(temporary)) File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
    private static string? Canonical(string path)
    {
        try { return Path.GetFullPath(path); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }
    public IReadOnlyList<RecentProjectEntry> Find(string current)
    {
        var paths = new List<string> { Path.GetFullPath(current) }; paths.AddRange(Read());
        string projects = Path.Combine(directory, "Projects");
        try
        {
            if (Directory.Exists(projects)) paths.AddRange(Directory.EnumerateFiles(projects, "*.albumproject").Where(p => !Path.GetFileName(p).Contains(".before-", StringComparison.OrdinalIgnoreCase)).OrderByDescending(File.GetLastWriteTimeUtc));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        string autosave = Path.GetFullPath(Path.Combine(directory, "Mobile.albumproject")); paths.Add(autosave);
        return paths.Select(Canonical).Where(p => p is not null).Cast<string>().Distinct(Comparer).Where(File.Exists).Take(20).Select(path => new RecentProjectEntry(path,
            Comparer.Equals(path, autosave) ? "Autosaved workspace" : Path.GetFileNameWithoutExtension(path), Comparer.Equals(path, Path.GetFullPath(current)))).ToArray();
    }
}
