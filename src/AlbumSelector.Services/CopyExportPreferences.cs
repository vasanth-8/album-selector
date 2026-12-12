using AlbumSelector.Core;
using System.Text.Json;

namespace AlbumSelector.Services;

public sealed class CopyExportPreferences
{
    public CopyConflictOptions Defaults { get; set; } = new();
    public List<CopyExportPreset> Presets { get; set; } = [];
    public static CopyExportPreferences Load(string? directory = null)
    {
        try { return JsonSerializer.Deserialize<CopyExportPreferences>(File.ReadAllText(Path.Combine(directory ?? AppPaths.Data, "copy-export-settings.json"))) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException) { return new(); }
    }
    public void Save(string? directory = null)
    {
        directory ??= AppPaths.Data;
        Directory.CreateDirectory(directory);
        string target = Path.Combine(directory, "copy-export-settings.json"), temp = target + "." + Guid.NewGuid().ToString("N") + ".partial";
        try { File.WriteAllText(temp, JsonSerializer.Serialize(this)); File.Move(temp, target, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
