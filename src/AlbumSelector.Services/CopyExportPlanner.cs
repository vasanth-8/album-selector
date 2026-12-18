using AlbumSelector.Core;
using System.Security.Cryptography;
using System.Text;

namespace AlbumSelector.Services;

public static class CopyExportPlanner
{
    public static async Task<CopyExportPlan> PlanAsync(string destination, IReadOnlyList<Photo> photos, CategoryOptions categories,
        CopyConflictOptions? options = null, IReadOnlyDictionary<string, CopyConflictOverride>? overrides = null,
        IPhotoSource? remote = null, DestinationNameRules? rules = null, bool archive = false, CancellationToken ct = default)
    {
        options ??= new();
        if (!Enum.IsDefined(options.Policy) || !Enum.IsDefined(options.RenameStrategy)) throw new ArgumentException("Invalid conflict options.");
        if (photos.Select(p => p.Id).Distinct().Count() != photos.Count) throw new ArgumentException("Photograph IDs must be unique.");
        if (options.RenameStrategy == ConflictRenameStrategy.CustomTemplate) ValidateTemplate(options.Template);
        string root = archive ? "Photos" : ExportService.NormalizeExportPath(destination);
        if (!archive) ExportService.RejectReparseAncestors(root);
        rules ??= archive ? new(false, true) : ProbeNameRules(root);
        var snapshot = photos.Select(CopySource.From).ToArray();
        var requested = snapshot.Select(p => Join(CategoryMapper.Map(p.ToPhoto(), categories), SafeFilename(p.Name))).ToArray();
        var inventory = archive ? new Dictionary<string, Existing>() : ReadInventory(root, requested, rules, ct);
        // Reuse the actual spelling of existing and already planned directories on insensitive destinations.
        var folders = new Dictionary<string, string>();
        for (int i = 0; i < requested.Length; i++)
        {
            string folder = "";
            foreach (string segment in Folder(requested[i]).Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                string path = Join(folder, segment), key = rules.Key(path);
                if (inventory.TryGetValue(key, out var existing) && existing.IsDirectory) path = existing.RelativePath;
                if (!folders.TryGetValue(key, out folder!)) folders[key] = folder = path;
            }
            requested[i] = Join(folder, Path.GetFileName(requested[i]));
        }
        var multiplicity = requested.GroupBy(rules.Key).ToDictionary(g => g.Key, g => g.Count());
        var reserved = new HashSet<string>(requested.Select(rules.Key));
        reserved.UnionWith(inventory.Keys);
        var allocated = new Dictionary<string, CopyPlanEntry>();
        var sources = snapshot.Where(p => p.DriveId is null).Select(p => rules.Key(ExportService.NormalizeExportPath(p.Path))).ToHashSet();
        var hashes = new Dictionary<string, string>();
        var entries = new List<CopyPlanEntry>(photos.Count);
        var priorGroups = new Dictionary<string, List<CopyPlanEntry>>();
        for (int i = 0; i < snapshot.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            var source = snapshot[i]; string path = requested[i], key = rules.Key(path);
            bool occupied = allocated.TryGetValue(key, out var earlier);
            inventory.TryGetValue(key, out var existing);
            bool conflict = multiplicity[key] > 1 || existing is not null;
            var choice = overrides?.GetValueOrDefault(source.Id);
            var policy = choice?.Policy ?? options.Policy;
            if (!Enum.IsDefined(policy)) throw new ArgumentException("Invalid conflict override.");
            if (!archive && sources.Contains(rules.Key(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)))))
                throw new IOException("An export destination matches a source photograph: " + path);
            CopyDisposition action = CopyDisposition.Copy; string reason = conflict ? "Selected photographs share this destination." : "No conflict.";
            string? expectedHash = null;
            if (!string.IsNullOrWhiteSpace(choice?.DestinationFilename))
            {
                string filename = choice.DestinationFilename;
                if (filename != CategoryMapper.SafeSegment(filename) || Path.GetExtension(filename) != Path.GetExtension(source.Name))
                    throw new ArgumentException("An override must be a safe filename preserving the original extension.");
                path = Join(Folder(path), filename); key = rules.Key(path);
                allocated.TryGetValue(key, out earlier); occupied = earlier is not null;
                inventory.TryGetValue(key, out existing);
                action = path == requested[i] ? CopyDisposition.Copy : CopyDisposition.Rename;
                reason = "Individual filename override.";
            }
            bool blocked = existing is not null || occupied;
            if (choice?.Policy == FilenameConflictPolicy.Skip)
            { action = CopyDisposition.Skip; reason = "Individual skip override."; }
            else if (blocked)
            {
                if (existing is not null && !archive) ExportService.RejectReparseAncestors(existing.Path);
                reason = existing is not null ? "Destination already exists." : "Destination reserved by an earlier selected photograph.";
                switch (policy)
                {
                    case FilenameConflictPolicy.Skip:
                        action = CopyDisposition.Skip; path = existing?.RelativePath ?? earlier?.ProposedPath ?? path; break;
                    case FilenameConflictPolicy.AskIndividually: action = CopyDisposition.Ask; break;
                    case FilenameConflictPolicy.CompareHashes:
                        {
                            string sourceHash = await SourceHashAsync(source, hashes, remote, ct);
                            string? otherHash = existing is { IsDirectory: false } ? await HashFileAsync(existing.Path, ct) :
                                existing is null && earlier is not null ? await SourceHashAsync(earlier.Source, hashes, remote, ct) : null;
                            string? identicalPath = sourceHash == otherHash ? existing?.RelativePath ?? earlier?.ProposedPath : null;
                            if (identicalPath is null && priorGroups.TryGetValue(rules.Key(requested[i]), out var previous))
                                foreach (var prior in previous.Where(p => p.Action != CopyDisposition.Ask))
                                    if (sourceHash == await SourceHashAsync(prior.Source, hashes, remote, ct)) { identicalPath = prior.ProposedPath; break; }
                            if (identicalPath is not null) { path = identicalPath; action = CopyDisposition.Skip; expectedHash = sourceHash; reason = "Identical SHA-256 content."; break; }
                        }
                        goto default;
                    case FilenameConflictPolicy.Overwrite when existing is { IsDirectory: false } && !occupied:
                        PlannedCopyExporter.RejectSourceTreeOverwrite(existing.Path, snapshot);
                        action = CopyDisposition.Overwrite;
                        path = existing.RelativePath;
                        expectedHash = await HashFileAsync(existing.Path, ct);
                        reason = "Replace existing destination only after explicit confirmation.";
                        break;
                    default:
                        path = AllocateName(path, source, options, rules, reserved);
                        action = CopyDisposition.Rename;
                        reason += " Keep both using a reserved unique name.";
                        break;
                }
            }
            else if (!options.RenameOnlyConflicts && action != CopyDisposition.Rename)
            { path = AllocateName(path, source, options, rules, reserved); action = CopyDisposition.Rename; reason = "Rename all enabled."; }
            // An override cannot redirect a copy onto any source, even when it was not the initial target.
            if (!archive && sources.Contains(rules.Key(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)))))
                throw new IOException("An export cannot replace a source photograph.");
            if (!archive) PlannedCopyExporter.SafeTarget(root, path, sources, rules);
            else if (Encoding.UTF8.GetByteCount("Photos/" + path) > 4000) throw new IOException("ZIP destination path is too long.");
            var entry = new CopyPlanEntry(source, requested[i], path, action, conflict || blocked, reason, expectedHash, choice?.Policy);
            entries.Add(entry);
            if (action is not CopyDisposition.Skip)
            {
                allocated[rules.Key(path)] = entry; reserved.Add(rules.Key(path));
                string groupKey = rules.Key(requested[i]);
                if (!priorGroups.TryGetValue(groupKey, out var group)) priorGroups[groupKey] = group = [];
                group.Add(entry);
            }
        }
        return new(root, entries.AsReadOnly(), options, rules, archive);
    }

    internal static string AllocateName(string original, CopySource source, CopyConflictOptions options, DestinationNameRules rules, HashSet<string> reserved)
    {
        string name = Path.GetFileNameWithoutExtension(original), ext = Path.GetExtension(original);
        string categoryPath = source.Category.Length > 0 ? source.Category : source.ToPhoto().Folder;
        string parent = categoryPath.Split('/', '\\').LastOrDefault() ?? "";
        string category = categoryPath.Replace('/', '_').Replace('\\', '_');
        string basis = options.RenameStrategy switch
        {
            ConflictRenameStrategy.ParentCategory => name + "_" + parent,
            ConflictRenameStrategy.CompleteCategoryPath => name + "_" + category,
            ConflictRenameStrategy.SourceName => source.SourceName + "_" + name,
            ConflictRenameStrategy.CustomTemplate => options.Template.Replace("{name}", name).Replace("{source}", source.SourceName)
                .Replace("{parent}", parent).Replace("{category}", category),
            _ => name
        };
        for (int n = 2; ; n++)
        {
            string stem = options.RenameStrategy == ConflictRenameStrategy.NumericSuffix ? $"{basis} ({n})" :
                basis.Contains("{n}") ? basis.Replace("{n}", n.ToString(System.Globalization.CultureInfo.InvariantCulture)) : n == 2 ? basis : $"{basis} ({n})";
            // Leave room for the numeric fallback and extension, even for very long templates.
            stem = CategoryMapper.SafeSegment(stem);
            if (stem.Length > 96 || Encoding.UTF8.GetByteCount(stem) > 160)
                stem = string.Concat(stem.EnumerateRunes().Take(40).Select(r => r.ToString())) + "_" + n;
            string candidate = Join(Folder(original), stem + ext);
            if (reserved.Add(rules.Key(candidate))) return candidate;
        }
    }

    private static void ValidateTemplate(string template)
    {
        if (string.IsNullOrWhiteSpace(template) || template.Length > 512) throw new ArgumentException("Supply a naming template of 1–512 characters.");
        string remaining = template;
        foreach (string token in new[] { "name", "source", "parent", "category", "n" }) remaining = remaining.Replace("{" + token + "}", "");
        if (remaining.Contains('{') || remaining.Contains('}') || remaining.Contains('/') || remaining.Contains('\\'))
            throw new ArgumentException("Template tokens: {name}, {source}, {parent}, {category}, {n}. Folder separators are not allowed.");
    }

    private static string SafeFilename(string name)
    {
        string extension = Path.GetExtension(name);
        if (Encoding.UTF8.GetByteCount(extension) > 32 || extension.Any(c => c < 32 || "<>:\"/\\|?*".Contains(c)))
            throw new ArgumentException("The photograph extension is invalid or too long.");
        return CategoryMapper.SafeSegment(Path.GetFileNameWithoutExtension(name)) + extension;
    }

    internal static string Join(string folder, string name) => folder.Length == 0 ? name : folder + "/" + name;
    internal static string Folder(string path) => Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
    internal static async Task<string> HashFileAsync(string path, CancellationToken ct)
    { await using var input = File.OpenRead(path); return Convert.ToHexString(await SHA256.HashDataAsync(input, ct)); }
    private static async Task<string> SourceHashAsync(CopySource source, Dictionary<string, string> cache, IPhotoSource? remote, CancellationToken ct)
    {
        if (cache.TryGetValue(source.Id, out var hash)) return hash;
        await using var input = await OpenSourceAsync(source, remote, ct);
        return cache[source.Id] = Convert.ToHexString(await SHA256.HashDataAsync(input, ct));
    }
    internal static Task<Stream> OpenSourceAsync(CopySource source, IPhotoSource? remote, CancellationToken ct) =>
        source.DriveId is null ? new LocalPhotoSource().OpenOriginalAsync(source.ToPhoto(), ct) : remote is not null ?
            remote.OpenOriginalAsync(source.ToPhoto(), ct) : throw new IOException("Reconnect Google Drive before exporting this original.");

    public static DestinationNameRules ProbeNameRules(string root)
    {
        // Probe the actual directory (including per-directory case flags), never infer from OS alone.
        Directory.CreateDirectory(root);
        string stem = Path.Combine(root, ".album-name-probe-" + Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllBytes(stem + "a", []);
            bool sensitive = !File.Exists(stem + "A");
            File.WriteAllBytes(stem + "é", []);
            return new(sensitive, File.Exists(stem + "e\u0301"));
        }
        finally { File.Delete(stem + "a"); File.Delete(stem + "é"); }
    }

    private sealed record Existing(string Path, string RelativePath, bool IsDirectory);
    private static Dictionary<string, Existing> ReadInventory(string root, string[] requested, DestinationNameRules rules, CancellationToken ct)
    {
        var entries = new Dictionary<string, Existing>();
        var loaded = new HashSet<string>();
        void Load(string directory)
        {
            if (!loaded.Add(rules.Key(directory)) || !Directory.Exists(directory)) return;
            ExportService.RejectReparseAncestors(directory);
            foreach (string item in Directory.EnumerateFileSystemEntries(directory))
            {
                ct.ThrowIfCancellationRequested();
                string relative = Path.GetRelativePath(root, item).Replace('\\', '/');
                if (!entries.TryAdd(rules.Key(relative), new(item, relative, Directory.Exists(item))))
                    throw new IOException("Destination contains ambiguous names under the selected filename rules: " + relative);
            }
        }
        foreach (string relative in requested)
        {
            string current = root; Load(current);
            foreach (string segment in Folder(relative).Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                string proposed = Path.Combine(current, segment);
                if (entries.TryGetValue(rules.Key(Path.GetRelativePath(root, proposed)), out var existing))
                {
                    if (!existing.IsDirectory) throw new IOException("A destination folder is blocked by a file: " + existing.RelativePath);
                    current = existing.Path;
                }
                else current = proposed;
                Load(current);
            }
        }
        return entries;
    }
}
