using AlbumSelector.Core;
using System.Text.Json;

namespace AlbumSelector.Services;

public sealed record PortableReview(string Id, bool Selected, bool Favourite, bool Rejected, int Rating,
    string Category, string Tags, string Colour, long SelectionOrder, bool BestShotOverride);
public sealed record PortableReviewSnapshot(int Schema, DateTime CreatedUtc, IReadOnlyList<PortableReview> Reviews);

/// <summary>Explicit metadata exchange. No originals, credentials, device paths or face data.</summary>
public static class ReviewSnapshotService
{
    public static Task WriteAsync(Stream output, IEnumerable<Photo> photos, CancellationToken ct = default) =>
        JsonSerializer.SerializeAsync(output, new PortableReviewSnapshot(1, DateTime.UtcNow, photos.Select(p =>
            new PortableReview(p.Id, p.IsSelected, p.IsFavourite, p.IsRejected, p.Rating, p.Category, p.Tags,
                p.Colour, p.SelectionOrder, p.BestShotOverride)).ToArray()), cancellationToken: ct);

    public static async Task<PortableReviewSnapshot> ReadAsync(Stream input, CancellationToken ct = default)
    {
        using var bounded = new MemoryStream(); var buffer = new byte[65536]; int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            if (bounded.Length + read > 16 * 1024 * 1024) throw new InvalidDataException("Review snapshot exceeds the 16 MiB limit.");
            await bounded.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        bounded.Position = 0;
        var snapshot = await JsonSerializer.DeserializeAsync<PortableReviewSnapshot>(bounded, cancellationToken: ct)
            ?? throw new InvalidDataException("Empty review snapshot.");
        if (snapshot.Schema != 1 || snapshot.Reviews is null || snapshot.Reviews.Count > 100000)
            throw new InvalidDataException("Unsupported or oversized review snapshot.");
        if (snapshot.Reviews.Any(r => r is null || string.IsNullOrWhiteSpace(r.Id) || r.Rating is < 0 or > 5
            || r.Category is null || r.Tags is null || r.Colour is null || r.SelectionOrder < 0)
            || snapshot.Reviews.Select(r => r.Id).Distinct().Count() != snapshot.Reviews.Count)
            throw new InvalidDataException("Invalid or duplicate review identities.");
        return snapshot;
    }

    // Call only after the user has reviewed conflicts. Missing IDs are preserved, never deleted.
    public static int Apply(PortableReviewSnapshot snapshot, IEnumerable<Photo> photos, bool overwriteExisting)
    {
        var map = snapshot.Reviews.ToDictionary(r => r.Id); int applied = 0;
        foreach (var p in photos)
        {
            if (!map.TryGetValue(p.Id, out var r)) continue;
            bool reviewed = p.IsSelected || p.IsFavourite || p.IsRejected || p.Rating != 0 || p.Category != "" || p.Tags != "" || p.Colour != "" || p.BestShotOverride;
            if (reviewed && !overwriteExisting) continue;
            p.IsSelected = r.Selected; p.IsFavourite = r.Favourite; p.IsRejected = r.Rejected; p.Rating = r.Rating;
            p.Category = r.Category; p.Tags = r.Tags; p.Colour = r.Colour; p.SelectionOrder = r.SelectionOrder;
            p.BestShotOverride = r.BestShotOverride; applied++;
        }
        return applied;
    }
}
