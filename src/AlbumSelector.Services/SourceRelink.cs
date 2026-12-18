using AlbumSelector.Core;
using System.Text;

namespace AlbumSelector.Services;

public sealed record RelinkFile(string RelativePath, PhotoReference Reference, Func<CancellationToken, Task<Stream>> Open);
public sealed record RelinkExpected(string Id, string Path, string RelativePath, long Size, string? Hash);
public sealed record RelinkMatch(RelinkExpected Expected, RelinkFile File);
public sealed record SourceRelinkPlan(PhotoSource Source, IReadOnlyList<RelinkMatch> Matches, IReadOnlyList<string> Missing, IReadOnlyList<string> Ambiguous)
{
    public string ProjectPath { get; init; } = "";
    public int Total => Matches.Count + Missing.Count + Ambiguous.Count;
    public string Summary => $"{Matches.Count:N0} matched; {Missing.Count:N0} missing; {Ambiguous.Count:N0} ambiguous; {Total:N0} saved photographs.";
}
public sealed record PreparedRelink(RelinkExpected Expected, string Path, long Size, string Hash);
public sealed record SourceRelinkReport(int Relinked, int Missing, int Ambiguous, string BackupPath);

public static class SourceRelinkPlanner
{
    public static SourceRelinkPlan Create(PhotoSource source, IEnumerable<Photo> photos, IReadOnlyList<RelinkFile> files)
    {
        if (source.Kind.StartsWith("drive", StringComparison.Ordinal)) throw new InvalidOperationException("Reconnect this Drive source using Google Drive instead of relinking a local folder.");
        if (files.Count > 100_000) throw new IOException("The selected folder exceeds the 100,000-file relink limit.");
        var index = files.Where(f => Safe(f.RelativePath)).GroupBy(f => Key(f.RelativePath)).ToDictionary(g => g.Key, g => g.ToArray());
        var names = files.Where(f => Safe(f.RelativePath)).GroupBy(f => Key(f.RelativePath.Split('/', '\\').Last())).ToDictionary(g => g.Key, g => g.ToArray());
        var matches = new List<RelinkMatch>(); var missing = new List<string>(); var ambiguous = new List<string>();
        foreach (var photo in photos.Where(p => p.SourceId == source.Id))
        {
            if (!Safe(photo.RelativePath)) throw new IOException("The saved project contains an unsafe relative photo path.");
            var candidates = index.GetValueOrDefault(Key(photo.RelativePath), []);
            // Individual picker imports have a synthetic identity prefix, not an original folder hierarchy.
            if (candidates.Length == 0 && source.Id == "mobile-imports") candidates = names.GetValueOrDefault(Key(photo.Name), []);
            if (candidates.Length == 0) missing.Add(photo.RelativePath);
            else if (candidates.Length > 1) ambiguous.Add(photo.RelativePath);
            else matches.Add(new(new(photo.Id, photo.Path, photo.RelativePath, photo.Size, photo.ContentHash), candidates[0]));
        }
        return new(source, matches, missing, ambiguous);
    }
    private static string Key(string value) => value.Replace('\\', '/').Normalize(NormalizationForm.FormC).ToUpperInvariant();
    private static bool Safe(string value) => value.Length > 0 && !value.Contains(':') && !value.Contains('\0') && !value.StartsWith('/') && !value.StartsWith('\\') && !value.Split('/', '\\').Any(s => s is ".." or "." or "");
}
