using AlbumSelector.Services;
using AlbumSelector.Core;
using System.Text.Json;

namespace AlbumSelector.App;

public sealed class UserPreferences
{
    public List<string> RecentProjects { get; set; } = [];
    public string Theme { get; set; } = "System";
    public string UpdateRepository { get; set; } = "";
    public bool BetaUpdates { get; set; }
    public double Width { get; set; } = 1440;
    public double Height { get; set; } = 900;
    public int ThumbnailColumns { get; set; } = 4;
    public int Workers { get; set; } = 2;
    public bool PromptForProjectCopyOnExit { get; set; } = true;
    public bool HdPreview { get; set; }
    public BestShotOptions BestShot { get; set; } = new();
    private static string FilePath => Path.Combine(AppPaths.Data, "preferences.json");
    public static UserPreferences Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<UserPreferences>(File.ReadAllText(FilePath)) ?? new() : new(); }
        catch (Exception e) when (e is IOException or JsonException) { return new(); }
    }
    public void Save()
    {
        var temp = FilePath + ".tmp"; File.WriteAllText(temp, JsonSerializer.Serialize(this)); File.Move(temp, FilePath, true);
    }
    public void Remember(string path)
    {
        RecentProjects.RemoveAll(x => x.Equals(path, StringComparison.OrdinalIgnoreCase));
        RecentProjects.Insert(0, path); RecentProjects = RecentProjects.Take(12).ToList(); Save();
    }
}
