namespace AlbumSelector.Core;

public sealed record ThumbnailStatus(HashSet<string> BestChoices, HashSet<string> Duplicates)
{
    public static ThumbnailStatus Calculate(IEnumerable<Photo> input)
    {
        var photos = input.ToArray(); var best = new HashSet<string>(StringComparer.Ordinal);
        var groups = photos.Where(p => !string.IsNullOrEmpty(p.SimilarGroup)).GroupBy(p => p.SimilarGroup).ToArray();
        foreach (var group in groups.Where(g => g.Count() > 1))
        {
            var preferred = group.Where(p => p.BestShotOverride || p.Quality.HasValue).OrderByDescending(p => p.BestShotOverride).ThenByDescending(p => p.Quality).ThenBy(p => p.Name, NaturalComparer.Instance).FirstOrDefault();
            if (preferred is not null) best.Add(preferred.Id);
        }
        var grouped = groups.Where(g => g.Count() > 1).SelectMany(g => g.Select(p => p.Id)).ToHashSet(StringComparer.Ordinal);
        foreach (var photo in photos.Where(p => p.BestShotOverride && !grouped.Contains(p.Id))) best.Add(photo.Id);
        var duplicates = photos.Where(p => !string.IsNullOrEmpty(p.DuplicateGroup)).GroupBy(p => p.DuplicateGroup).Where(g => g.Count() > 1).SelectMany(g => g.Select(p => p.Id)).ToHashSet(StringComparer.Ordinal);
        return new(best, duplicates);
    }
}
