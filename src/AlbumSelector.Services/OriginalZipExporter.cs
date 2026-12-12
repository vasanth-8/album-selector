using AlbumSelector.Core;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace AlbumSelector.Services;

public static class OriginalZipExporter
{
    public static async Task ExportAsync(Stream output, IReadOnlyList<Photo> photos, IPhotoSource source,
        CategoryOptions options, CancellationToken ct = default, CopyConflictOptions? conflicts = null)
    {
        var plan = await CopyExportPlanner.PlanAsync("Photos", photos, options, conflicts, remote: source, archive: true, ct: ct);
        await ExportPlannedAsync(output, plan, source, ct: ct);
    }

    public static async Task<CopyExportReport> ExportPlannedAsync(Stream output, CopyExportPlan plan, IPhotoSource source,
        Func<CopyPlanEntry, CancellationToken, Task<CopyConflictOverride?>>? ask = null, CancellationToken ct = default)
    {
        if (!plan.IsArchive) throw new ArgumentException("An archive plan is required.");
        if (plan.RequiresReview && !plan.Confirmed) throw new InvalidOperationException("Review batch conflicts before exporting originals.");
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, true);
        var names = new HashSet<string>();
        var hashes = new Dictionary<string, string>();
        var results = new List<CopyExportResult>();
        bool cancelled = false;
        var reserved = plan.Entries.Select(e => plan.NameRules.Key(e.ProposedPath)).ToHashSet();
        var buffer = new byte[65536];
        foreach (var entry in plan.Entries)
        {
            string relative = entry.ProposedPath; string? staging = null; bool writingEntry = false;
            CopyExportResult Result(string status, string? hash = null, string? error = null) => new(entry.Source.Id, entry.Source.Name,
                entry.Source.RelativePath, "Photos/" + entry.RequestedPath, "Photos/" + entry.ProposedPath, "Photos/" + relative, status,
                relative != entry.RequestedPath || Path.GetFileName(relative) != entry.Source.Name, Sha256: hash, Error: error, PlannedAction: entry.Action);
            try
            {
                if (cancelled) throw new OperationCanceledException(ct);
                ct.ThrowIfCancellationRequested();
                var action = entry.Action;
                if (action == CopyDisposition.Ask)
                {
                    var choice = ask is null ? null : await ask(entry, ct);
                    if (choice is null) throw new OperationCanceledException(ct);
                    if (choice.Policy == FilenameConflictPolicy.Skip) action = CopyDisposition.Skip;
                    else if (choice.Policy == FilenameConflictPolicy.CompareHashes)
                    {
                        await using var input = await source.OpenOriginalAsync(entry.Source.ToPhoto(), ct);
                        string hash = Convert.ToHexString(await SHA256.HashDataAsync(input, ct));
                        action = hashes.GetValueOrDefault(plan.NameRules.Key(relative)) == hash ? CopyDisposition.Skip : CopyDisposition.Rename;
                    }
                    else action = CopyDisposition.Rename;
                }
                if (action == CopyDisposition.Skip)
                {
                    if (entry.ExpectedDestinationHash is { } expected)
                    {
                        await using var input = await source.OpenOriginalAsync(entry.Source.ToPhoto(), ct);
                        if (Convert.ToHexString(await SHA256.HashDataAsync(input, ct)) != expected || hashes.GetValueOrDefault(plan.NameRules.Key(relative)) != expected)
                            throw new IOException("Content changed since preview. Re-plan this photograph.");
                    }
                    results.Add(Result("Skipped")); continue;
                }
                if (names.Contains(plan.NameRules.Key(relative))) relative = CopyExportPlanner.AllocateName(relative, entry.Source, plan.Options, plan.NameRules, reserved);
                if (Path.IsPathRooted(relative) || relative.Split('/', '\\').Any(s => s is ".." or ".")) throw new IOException("Unsafe ZIP path.");
                // Stage one original at a time: a failed source must not become a partial image in the ZIP.
                staging = Path.Combine(AppPaths.PhysicalDirectory(AppPaths.Cache), ".zip-" + Guid.NewGuid().ToString("N") + ".partial");
                string sha256;
                await using (var input = await source.OpenOriginalAsync(entry.Source.ToPhoto(), ct))
                {
                    await using var file = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous);
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    int read;
                    while ((read = await input.ReadAsync(buffer, ct)) > 0)
                    { hash.AppendData(buffer, 0, read); await file.WriteAsync(buffer.AsMemory(0, read), ct); }
                    sha256 = Convert.ToHexString(hash.GetHashAndReset());
                }
                if (entry.Source.Size > 0 && new FileInfo(staging).Length != entry.Source.Size) throw new IOException("Source size changed during ZIP export.");
                if (await CopyExportPlanner.HashFileAsync(staging, ct) != sha256) throw new IOException("ZIP staging checksum verification failed.");
                writingEntry = true;
                var item = zip.CreateEntry("Photos/" + relative, CompressionLevel.NoCompression);
                if (entry.Source.ModifiedUtc.Year is >= 1980 and <= 2107) item.LastWriteTime = new DateTimeOffset(DateTime.SpecifyKind(entry.Source.ModifiedUtc, DateTimeKind.Utc));
                await using (var file = File.OpenRead(staging))
                await using (var destination = item.Open()) await file.CopyToAsync(destination);
                names.Add(plan.NameRules.Key(relative)); hashes[plan.NameRules.Key(relative)] = sha256;
                results.Add(Result("Copied", sha256));
            }
            catch (OperationCanceledException) when (!writingEntry) { cancelled = true; results.Add(Result("Cancelled")); }
            catch (Exception e) when (!writingEntry && e is IOException or UnauthorizedAccessException or HttpRequestException)
            { results.Add(Result("Failed", error: e.Message)); }
            finally { if (staging is not null && File.Exists(staging)) File.Delete(staging); }
        }
        var report = new CopyExportReport(results.AsReadOnly(), plan.Options.WriteManifest ? "Export-summary.json" : null);
        if (plan.Options.WriteManifest)
        {
            await using var manifest = zip.CreateEntry("Export-summary.json").Open();
            await JsonSerializer.SerializeAsync(manifest, new
            {
                schema = 2,
                report.Summary,
                report.Copied,
                report.Renamed,
                report.Skipped,
                report.Overwritten,
                report.Failed,
                report.Cancelled,
                report.Entries
            });
        }
        return report;
    }
}
