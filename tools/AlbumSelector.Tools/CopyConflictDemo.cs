using AlbumSelector.Core;
using AlbumSelector.Services;
using SkiaSharp;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

internal static class CopyConflictDemo
{
    public static async Task RunAsync(string root)
    {
        string demo = Path.Combine(root, "artifacts", "conflict-examples", Guid.NewGuid().ToString("N"));
        string sources = Path.Combine(demo, "Sources");
        string[] names = ["Wedding/Candid/IMG_001.jpg", "Reception/Candid/IMG_001.jpg", "Wedding/IMG_002.jpg", "Flowers/IMG_003.jpg", "Jewellery/IMG_004.jpg", "Reception/IMG_002.jpg"];
        SKColor[] colors = [SKColors.Blue, SKColors.Red, SKColors.Green, SKColors.Pink, SKColors.Gold, SKColors.Purple];
        var photos = new List<Photo>(); var originalHashes = new Dictionary<string, string>();
        for (int i = 0; i < names.Length; i++)
        {
            string file = Path.Combine(sources, names[i].Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var bitmap = new SKBitmap(320, 240); using var canvas = new SKCanvas(bitmap); canvas.Clear(colors[i]);
            using var image = SKImage.FromBitmap(bitmap); using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90); File.WriteAllBytes(file, data.ToArray());
            var photo = new Photo { Path = file, RelativePath = names[i], SourceName = "Synthetic camera", Size = new FileInfo(file).Length, ModifiedUtc = File.GetLastWriteTimeUtc(file), IsSelected = true };
            photos.Add(photo); originalHashes[photo.Id] = await Hash(file);
        }
        var reports = new List<object>();
        foreach (var mode in new[] { CategoryMode.Flat, CategoryMode.Hierarchy })
        {
            string destination = Path.Combine(demo, mode.ToString()); Directory.CreateDirectory(destination);
            if (mode == CategoryMode.Flat) File.Copy(photos[3].Path, Path.Combine(destination, "IMG_001.jpg"));
            var plan = await CopyExportPlanner.PlanAsync(destination, photos, new(mode));
            await File.WriteAllTextAsync(Path.Combine(demo, mode + "-preview.json"), JsonSerializer.Serialize(plan.Entries.Select(e => new { e.Source.Id, e.Source.RelativePath, e.ProposedPath, e.Action, e.Explanation }), new JsonSerializerOptions { WriteIndented = true }));
            var report = await PlannedCopyExporter.ExecuteAsync(plan.Confirm());
            if (report.Copied != photos.Count || report.Failed != 0 || report.Entries.Any(e => e.RuntimeDifference)) throw new IOException("Example export did not match its preview.");
            foreach (var entry in report.Entries)
                if (originalHashes[entry.PhotoId] != await Hash(Path.Combine(destination, entry.ActualDestination!))) throw new IOException("Example output hash mismatch.");
            reports.Add(new { mode, report.Summary, report.ManifestPath });
        }
        var archivePlan = await CopyExportPlanner.PlanAsync("Photos", photos, new(CategoryMode.Flat), archive: true);
        string archive = Path.Combine(demo, "Selected-originals.zip");
        await using (var output = File.Create(archive)) await OriginalZipExporter.ExportPlannedAsync(output, archivePlan.Confirm(), new LocalPhotoSource());
        using (var zip = ZipFile.OpenRead(archive))
            foreach (var entry in archivePlan.Entries)
            {
                await using var input = zip.GetEntry("Photos/" + entry.ProposedPath)!.Open();
                if (Convert.ToHexString(await SHA256.HashDataAsync(input)) != originalHashes[entry.Source.Id]) throw new IOException("ZIP integrity mismatch.");
            }
        foreach (var photo in photos) if (await Hash(photo.Path) != originalHashes[photo.Id]) throw new IOException("A source photograph changed.");
        await File.WriteAllTextAsync(Path.Combine(root, "artifacts", "CONFLICT_EXAMPLE_REPORT.json"), JsonSerializer.Serialize(new
        {
            directory = demo,
            selected = photos.Count,
            reports,
            zip = archive,
            verified = "Reopened every copied image and ZIP entry; SHA-256 matches sources; generated destination paths match confirmed previews; source hashes unchanged."
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("Verified synthetic conflict examples: " + demo);
    }
    private static async Task<string> Hash(string path)
    { await using var file = File.OpenRead(path); return Convert.ToHexString(await SHA256.HashDataAsync(file)); }
}
