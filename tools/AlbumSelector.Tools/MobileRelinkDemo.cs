using AlbumSelector.Core;
using AlbumSelector.Services;
using SkiaSharp;
using System.Security.Cryptography;
using System.Text.Json;

internal static class MobileRelinkDemo
{
    public static async Task RunAsync(string root)
    {
        string directory = Path.Combine(root, "artifacts", "mobile-relink-fixture-" + Guid.NewGuid().ToString("N"));
        var source = new PhotoSource("relink-fixture", "Transferred Wedding", "X:\\OldComputer\\Wedding", "local");
        var photos = new List<Photo>();
        foreach (var (relative, colour, selected) in new[] { ("Family/keep.jpg", SKColors.CornflowerBlue, true), ("Other/leave.jpg", SKColors.Orange, false) })
        {
            string path = Path.Combine(directory, "Originals", relative.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var bitmap = new SKBitmap(640, 480); using (var canvas = new SKCanvas(bitmap)) canvas.Clear(colour);
            using var image = SKImage.FromBitmap(bitmap); using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 90); await File.WriteAllBytesAsync(path, jpeg.ToArray());
            photos.Add(new Photo
            {
                Id = "fixture-" + photos.Count,
                SourceId = source.Id,
                SourceName = source.Name,
                RelativePath = relative,
                Path = source.Location + "\\" + relative.Replace('/', '\\'),
                Size = new FileInfo(path).Length,
                ModifiedUtc = DateTime.UtcNow,
                IsSelected = selected,
                Category = selected ? "Wedding" : "",
                Rating = selected ? 4 : 0,
                IsFavourite = selected,
                Tags = selected ? "Family, Candid" : "",
                SelectionOrder = selected ? 1 : 0,
                ContentHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path)))
            });
        }
        string project = Path.Combine(directory, "Transferred.albumproject");
        await using (var store = new ProjectStore(project)) { await store.InitialiseAsync(); await store.AddSourceAsync(source); await store.UpsertPhotosAsync(photos); await store.SaveReviewAsync(photos); }
        var report = new { Directory = directory, Project = project, SourceId = source.Id, KeptSha256 = photos[0].ContentHash };
        string json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(Path.Combine(root, "artifacts", "MOBILE_RELINK_FIXTURE.json"), json); Console.WriteLine(json);
    }
}
