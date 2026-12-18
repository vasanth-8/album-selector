using AlbumSelector.Core;
using System.Security.Cryptography;
using System.Text.Json;

namespace AlbumSelector.Services;

public static class PlannedCopyExporter
{
    public static async Task<CopyExportReport> ExecuteAsync(CopyExportPlan plan, IPhotoSource? remote = null,
        IProgress<ExportProgress>? progress = null,
        Func<CopyPlanEntry, CancellationToken, Task<CopyConflictOverride?>>? ask = null, CancellationToken ct = default)
    {
        if (plan.IsArchive) throw new ArgumentException("Use the ZIP exporter for archive plans.");
        if (plan.RequiresReview && !plan.Confirmed) throw new InvalidOperationException("Review batch conflicts before copying.");
        if (plan.Entries.Any(e => e.Action == CopyDisposition.Overwrite) && !plan.OverwriteAuthorized)
            throw new InvalidOperationException("Explicit overwrite confirmation is required.");
        string root = ExportService.NormalizeExportPath(plan.Destination);
        ExportService.RejectReparseAncestors(root);
        Directory.CreateDirectory(root);
        var sourcePaths = plan.Entries.Where(e => e.Source.DriveId is null).Select(e => plan.NameRules.Key(ExportService.NormalizeExportPath(e.Source.Path))).ToHashSet();
        var reserved = plan.Entries.Select(e => plan.NameRules.Key(e.ProposedPath)).ToHashSet();
        var written = new HashSet<string>();
        var results = new List<CopyExportResult>();
        bool cancelled = false;
        string? manifest = plan.Options.WriteManifest ? ExportService.UniquePath(Path.Combine(root, "AlbumSelector-export-manifest.json")) : null;
        if (manifest is not null) reserved.Add(plan.NameRules.Key(Path.GetRelativePath(root, manifest)));
        var drive = new DriveInfo(Path.GetPathRoot(root)!);
        if (drive.IsReady && drive.AvailableFreeSpace < plan.Entries.Where(e => e.Action != CopyDisposition.Skip).Sum(e => Math.Max(0, e.Source.Size)))
            throw new IOException("The destination has insufficient free space.");
        foreach (var entry in plan.Entries)
        {
            string relative = entry.ProposedPath; string? partial = null;
            var source = entry.Source; bool overwrite = false;
            CopyExportResult Result(string status, string? hash = null, string? error = null) => new(source.Id, source.Name, source.RelativePath,
                entry.RequestedPath, entry.ProposedPath, relative, status, relative != entry.RequestedPath || Path.GetFileName(relative) != source.Name, overwrite, hash, error, entry.Action);
            try
            {
                if (cancelled) throw new OperationCanceledException(ct);
                ct.ThrowIfCancellationRequested();
                string target = SafeTarget(root, relative, sourcePaths, plan.NameRules);
                if (entry.Action == CopyDisposition.Skip)
                {
                    if (entry.ExpectedDestinationHash is { } expected)
                    {
                        await using var input = await CopyExportPlanner.OpenSourceAsync(source, remote, ct);
                        string sourceHash = Convert.ToHexString(await SHA256.HashDataAsync(input, ct));
                        string? existing = FindExisting(target, plan.NameRules);
                        if (sourceHash != expected || existing is null || Directory.Exists(existing) || await CopyExportPlanner.HashFileAsync(existing, ct) != expected)
                            throw new IOException("Content changed since the hash-comparison preview. Re-plan this photograph.");
                    }
                    results.Add(Result("Skipped"));
                    continue;
                }
                var policy = entry.OverridePolicy ?? plan.Options.Policy;
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                ExportService.RejectReparseAncestors(Path.GetDirectoryName(target)!);
                partial = Path.Combine(Path.GetDirectoryName(target)!, ".album-" + Guid.NewGuid().ToString("N") + ".partial");
                string hash;
                await using (var input = await CopyExportPlanner.OpenSourceAsync(source, remote, ct))
                {
                    using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    await using var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous);
                    var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(65536);
                    try
                    {
                        int read;
                        while ((read = await input.ReadAsync(buffer.AsMemory(0, 65536), ct)) > 0)
                        { sha.AppendData(buffer, 0, read); await output.WriteAsync(buffer.AsMemory(0, read), ct); }
                    }
                    finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
                    await output.FlushAsync(ct); output.Flush(true);
                    hash = Convert.ToHexString(sha.GetHashAndReset());
                }
                if (source.Size > 0 && new FileInfo(partial).Length != source.Size) throw new IOException("Source size changed. Rescan before retrying.");
                if (hash != await CopyExportPlanner.HashFileAsync(partial, ct)) throw new IOException("Copy checksum verification failed.");
                if (source.ModifiedUtc.Year >= 1601) File.SetLastWriteTimeUtc(partial, source.ModifiedUtc);
                // Recheck immediately before atomic finalisation, including conflicts appearing during streaming.
                for (int attempt = 0; ; attempt++)
                {
                    if (attempt >= 64) throw new IOException("Destination keeps changing. Re-plan the export.");
                    ct.ThrowIfCancellationRequested();
                    target = SafeTarget(root, relative, sourcePaths, plan.NameRules);
                    string? existing = FindExisting(target, plan.NameRules);
                    if (existing is not null)
                    {
                        ExportService.RejectReparseAncestors(existing);
                        bool plannedOverwrite = entry.Action == CopyDisposition.Overwrite && relative == entry.ProposedPath &&
                            !Directory.Exists(existing) && await CopyExportPlanner.HashFileAsync(existing, ct) == entry.ExpectedDestinationHash;
                        bool promptOverwrite = false;
                        if (policy == FilenameConflictPolicy.AskIndividually || policy == FilenameConflictPolicy.Overwrite && !plannedOverwrite)
                        {
                            var decision = ask is null ? null : await ask(entry with { ProposedPath = relative, Explanation = "Unexpected runtime destination conflict." }, ct);
                            if (decision is null)
                            {
                                if (ask is not null) throw new OperationCanceledException(ct);
                                throw new IOException("Unexpected conflict requires a decision; destination preserved.");
                            }
                            policy = decision.Policy; promptOverwrite = policy == FilenameConflictPolicy.Overwrite;
                        }
                        if (policy == FilenameConflictPolicy.Skip) { relative = Path.GetRelativePath(root, existing).Replace('\\', '/'); results.Add(Result("Skipped")); break; }
                        if (policy == FilenameConflictPolicy.CompareHashes && !Directory.Exists(existing) && hash == await CopyExportPlanner.HashFileAsync(existing, ct))
                        { relative = Path.GetRelativePath(root, existing).Replace('\\', '/'); results.Add(Result("Skipped", hash)); break; }
                        if ((plannedOverwrite || promptOverwrite) && !written.Contains(plan.NameRules.Key(relative)) && !Directory.Exists(existing))
                        {
                            SafeTarget(root, Path.GetRelativePath(root, existing), sourcePaths, plan.NameRules);
                            RejectSourceTreeOverwrite(existing, plan.Entries.Select(e => e.Source));
                            File.Move(partial, existing, true); overwrite = true; relative = Path.GetRelativePath(root, existing).Replace('\\', '/');
                            results.Add(Result("Copied", hash)); written.Add(plan.NameRules.Key(relative)); break;
                        }
                        relative = CopyExportPlanner.AllocateName(relative, source, plan.Options, plan.NameRules, reserved);
                        continue;
                    }
                    try { File.Move(partial, target, false); }
                    catch (IOException) when (File.Exists(target) || Directory.Exists(target)) { continue; }
                    written.Add(plan.NameRules.Key(relative)); results.Add(Result("Copied", hash)); break;
                }
            }
            catch (OperationCanceledException)
            { cancelled = true; results.Add(Result("Cancelled")); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or HttpRequestException or ArgumentException or NotSupportedException)
            { results.Add(Result("Failed", error: e.Message)); }
            finally
            {
                if (partial is not null && File.Exists(partial)) File.Delete(partial);
                progress?.Report(new(results.Count, plan.Entries.Count, source.Name));
            }
        }
        var report = new CopyExportReport(results.AsReadOnly(), manifest);
        if (manifest is not null)
        {
            // Cancellation must not discard the report for already completed copies.
            string temp = Path.Combine(root, ".manifest-" + Guid.NewGuid().ToString("N") + ".partial");
            try
            {
                await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(new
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
                }, new JsonSerializerOptions { WriteIndented = true }));
                manifest = ExportService.UniquePath(manifest); File.Move(temp, manifest, false);
                report = report with { ManifestPath = manifest };
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        return report;
    }

    internal static string SafeTarget(string root, string relative, HashSet<string> sources, DestinationNameRules rules)
    {
        if (Path.IsPathRooted(relative) || relative.Split('/', '\\').Any(s => s is ".." or ".")) throw new IOException("Invalid planned destination path.");
        string target = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!target.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new IOException("Destination escapes the export folder.");
        if (sources.Contains(rules.Key(target))) throw new IOException("An export cannot replace a source photograph.");
        ExportService.RejectReparseAncestors(target);
        if (System.Text.Encoding.UTF8.GetByteCount(target) > (OperatingSystem.IsWindows() ? 32000 : 4000)) throw new IOException("Destination path is too long.");
        return target;
    }

    internal static string? FindExisting(string target, DestinationNameRules rules)
    {
        if (File.Exists(target) || Directory.Exists(target)) return target;
        string folder = Path.GetDirectoryName(target)!;
        if (!Directory.Exists(folder)) return null;
        string key = rules.Key(Path.GetFileName(target));
        return Directory.EnumerateFileSystemEntries(folder).FirstOrDefault(p => rules.Key(Path.GetFileName(p)) == key);
    }

    internal static void RejectSourceTreeOverwrite(string destination, IEnumerable<CopySource> sources)
    {
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        string target = ExportService.NormalizeExportPath(destination);
        foreach (var source in sources.Where(s => s.DriveId is null))
        {
            string path = ExportService.NormalizeExportPath(source.Path);
            string suffix = source.RelativePath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            string root = path.EndsWith(Path.DirectorySeparatorChar + suffix, comparison) ? path[..^(suffix.Length)] : Path.GetDirectoryName(path)! + Path.DirectorySeparatorChar;
            if (target.StartsWith(root, comparison)) throw new IOException("Overwriting within a source folder is blocked. Choose an export destination outside the source folders.");
        }
    }
}
