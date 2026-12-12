using AlbumSelector.Core;

namespace AlbumSelector.Services;

public static class DriveProjectRepair
{
    public static async Task<int> ConsolidateAsync(ProjectStore store, List<Photo> photos)
    {
        var groups = photos.Where(p => p.DriveId is not null).GroupBy(p => p.DriveId, StringComparer.Ordinal).Where(g => g.Count() > 1).ToArray();
        if (groups.Length == 0) return 0;
        await store.BackupAsync(store.FilePath + ".before-drive-dedup-" + Guid.NewGuid().ToString("N") + ".bak");
        var survivors = new List<Photo>(); var removed = new List<string>();
        foreach (var group in groups)
        {
            var ordered = group.OrderByDescending(p => p.IsSelected).ThenByDescending(p => p.Rating).ToArray(); var keep = ordered[0];
            keep.IsSelected = ordered.Any(p => p.IsSelected); keep.IsFavourite = ordered.Any(p => p.IsFavourite);
            keep.IsRejected = !keep.IsSelected && ordered.Any(p => p.IsRejected); keep.Rating = ordered.Max(p => p.Rating);
            keep.BestShotOverride = ordered.Any(p => p.BestShotOverride);
            keep.Category = ordered.Select(p => p.Category).FirstOrDefault(s => s.Length > 0) ?? "";
            keep.Colour = ordered.Select(p => p.Colour).FirstOrDefault(s => s.Length > 0) ?? "";
            keep.Tags = string.Join(", ", ordered.SelectMany(p => p.Tags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)).Distinct(StringComparer.OrdinalIgnoreCase));
            keep.SelectionOrder = ordered.Where(p => p.SelectionOrder > 0).Select(p => p.SelectionOrder).DefaultIfEmpty(0).Min();
            survivors.Add(keep);
            foreach (var duplicate in ordered.Skip(1)) { removed.Add(duplicate.Id); photos.Remove(duplicate); }
        }
        await store.SaveReviewAsync(survivors); await store.RemoveDuplicatePhotoEntriesAsync(removed);
        return removed.Count;
    }
}
