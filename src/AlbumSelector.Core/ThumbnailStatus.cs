namespace AlbumSelector.Core;

public sealed record ThumbnailStatus(HashSet<string> BestChoices, HashSet<string> Duplicates)
{
    // Exact identities can bridge an old saved duplicate group and an analysed similar group.
    // Only group IDs are joined here; no new visual similarity is inferred.
    public static IReadOnlyList<Photo[]> RecommendationGroups(IEnumerable<Photo> input)
    {
        var photos = input.ToArray();
        var parents = Enumerable.Range(0, photos.Length).ToArray();
        int Root(int i) { while (parents[i] != i) { parents[i] = parents[parents[i]]; i = parents[i]; } return i; }
        var seen = new Dictionary<(bool Exact, string Id), int>();
        for (int i = 0; i < photos.Length; i++)
        {
            foreach (var key in new[] { (false, photos[i].SimilarGroup), (true, photos[i].DuplicateGroup) })
            {
                if (string.IsNullOrEmpty(key.Item2)) continue;
                if (seen.TryGetValue(key!, out int previous)) parents[Root(i)] = Root(previous);
                else seen[key!] = i;
            }
        }
        return photos.Select((p, i) => (Photo: p, Root: Root(i))).GroupBy(p => p.Root)
            .Select(g => g.Select(p => p.Photo).ToArray()).ToArray();
    }

    public static Photo Preferred(IEnumerable<Photo> photos) => photos.OrderByDescending(p => p.BestShotOverride)
        .ThenByDescending(p => p.Quality).ThenBy(p => p.Name, NaturalComparer.Instance)
        .ThenBy(p => p.Id, StringComparer.Ordinal).First();

    public static string Explanation(Photo photo) => photo.BestShotOverride ? "Your preferred photograph" :
        photo.DuplicateGroup is not null ? "Best choice from similar shots or identical copies. Equal copies use a consistent representative; no quality advantage is implied." :
        "Highest-ranked photograph in this similar-photo group";

    public static ThumbnailStatus Calculate(IEnumerable<Photo> input)
    {
        var photos = input.ToArray(); var best = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in RecommendationGroups(photos))
        {
            bool exact = group.Any(p => p.DuplicateGroup is not null);
            if ((group.Length > 1 && (exact || group.Any(p => p.Quality.HasValue))) || group.Any(p => p.BestShotOverride))
                best.Add(Preferred(group).Id);
        }
        var duplicates = photos.Where(p => !string.IsNullOrEmpty(p.DuplicateGroup)).GroupBy(p => p.DuplicateGroup)
            .Where(g => g.Count() > 1).SelectMany(g => g.Select(p => p.Id)).ToHashSet(StringComparer.Ordinal);
        return new(best, duplicates);
    }
}
