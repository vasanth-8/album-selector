using System.Text.Json;

namespace AlbumSelector.Services;

public sealed class UpdatePreferences
{
    public string Repository { get; set; } = DefaultRepository;
    public bool CheckOnStartup { get; set; } = true;
    public bool IncludePrereleases { get; set; } = CurrentVersion.Contains('-');
    public static string CurrentVersion => typeof(UpdatePreferences).Assembly.GetCustomAttributes(false)
        .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0] ?? "0.0.0";
    public static string DefaultRepository
    {
        get
        {
            using var stream = typeof(UpdatePreferences).Assembly.GetManifestResourceStream("AlbumSelector.UpdateSource.json")!;
            using var json = JsonDocument.Parse(stream);
            return json.RootElement.GetProperty("repository").GetString() ?? "";
        }
    }
    public static UpdatePreferences Load(string? directory = null)
    {
        try
        {
            string path = Path.Combine(directory ?? AppPaths.Data, "updates.json");
            var result = File.Exists(path) ? JsonSerializer.Deserialize<UpdatePreferences>(File.ReadAllText(path)) ?? new() : new();
            if (string.IsNullOrWhiteSpace(result.Repository)) result.Repository = DefaultRepository;
            return result;
        }
        catch (Exception e) when (e is IOException or JsonException) { return new(); }
    }
    public void Save(string? directory = null)
    {
        string path = Path.Combine(directory ?? AppPaths.Data, "updates.json");
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temporary, JsonSerializer.Serialize(this)); File.Move(temporary, path, true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public static (string Platform, string Architecture, string Type) Target()
    {
        string platform = OperatingSystem.IsAndroid() ? "Android" : OperatingSystem.IsIOS() ? "iOS" :
            OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "macOS" : "Linux";
        return (platform, System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant(),
            platform == "Android" ? "apk" : platform == "iOS" ? "ipa" : platform == "Windows" ? "exe" : platform == "macOS" ? "dmg" : "deb");
    }
    public static async Task<AvailableUpdate?> CheckAtStartupAsync(CancellationToken ct = default)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        return await CheckAtStartupAsync(client, null, ct);
    }
    public static async Task<AvailableUpdate?> CheckAtStartupAsync(HttpClient client, string? directory, CancellationToken ct = default)
    {
        var preferences = Load(directory);
        if (!preferences.CheckOnStartup || string.IsNullOrWhiteSpace(preferences.Repository)) return null;
        var target = Target();
        return await new ReleaseUpdateService(client, preferences.Repository).CheckAsync(CurrentVersion, target.Platform,
            target.Architecture, target.Type, preferences.IncludePrereleases, ct);
    }
}
