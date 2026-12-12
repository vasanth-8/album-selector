namespace AlbumSelector.Core;

public enum FilenameConflictPolicy { AskOnce, KeepBoth, Skip, Overwrite, CompareHashes, AskIndividually }
public enum ConflictRenameStrategy { NumericSuffix, ParentCategory, CompleteCategoryPath, SourceName, CustomTemplate }
public enum CopyDisposition { Copy, Rename, Skip, Overwrite, Ask }

public sealed record CopyConflictOptions
{
    public FilenameConflictPolicy Policy { get; init; } = FilenameConflictPolicy.AskOnce;
    public ConflictRenameStrategy RenameStrategy { get; init; } = ConflictRenameStrategy.NumericSuffix;
    public string Template { get; init; } = "{name}_{source}_{n}";
    public bool RenameOnlyConflicts { get; init; } = true;
    public bool WriteManifest { get; init; } = true;
}

public sealed record CopyConflictOverride(FilenameConflictPolicy Policy, string? DestinationFilename = null);
public sealed record CopyExportPreset(string Name, CopyConflictOptions Conflicts, CategoryOptions Categories);

// Explicit semantics also let archive/browser adapters plan without native filesystem access.
public sealed record DestinationNameRules(bool CaseSensitive, bool UnicodeEquivalent)
{
    public string Key(string path)
    {
        string key = path.Replace('\\', '/');
        if (UnicodeEquivalent) key = key.Normalize(System.Text.NormalizationForm.FormC);
        return CaseSensitive ? key : key.ToUpperInvariant();
    }
}

public sealed record CopySource(string Id, string Path, string RelativePath, string SourceName, string Category,
    long Size, DateTime ModifiedUtc, string? DriveId, string? ResourceKey,
    DateTime? CaptureUtc = null, int Rating = 0, string Colour = "", string SourceId = "")
{
    public string Name => System.IO.Path.GetFileName(RelativePath);
    public Photo ToPhoto() => new()
    {
        Id = Id,
        Path = Path,
        RelativePath = RelativePath,
        SourceName = SourceName,
        Category = Category,
        Size = Size,
        ModifiedUtc = ModifiedUtc,
        DriveId = DriveId,
        ResourceKey = ResourceKey,
        CaptureUtc = CaptureUtc,
        Rating = Rating,
        Colour = Colour,
        SourceId = SourceId
    };
    public static CopySource From(Photo p) => new(p.Id, p.Path, p.RelativePath, p.SourceName, p.Category, p.Size, p.ModifiedUtc, p.DriveId, p.ResourceKey,
        p.CaptureUtc, p.Rating, p.Colour, p.SourceId);
}

public sealed record CopyPlanEntry(CopySource Source, string RequestedPath, string ProposedPath, CopyDisposition Action,
    bool HasConflict, string Explanation, string? ExpectedDestinationHash = null, FilenameConflictPolicy? OverridePolicy = null);

public sealed record CopyExportPlan(string Destination, IReadOnlyList<CopyPlanEntry> Entries, CopyConflictOptions Options,
    DestinationNameRules NameRules, bool IsArchive = false, bool Confirmed = false, bool OverwriteAuthorized = false)
{
    public int SelectedCount => Entries.Count;
    public int ConflictingCount => Entries.Count(e => e.HasConflict);
    public int NonConflictingCount => SelectedCount - ConflictingCount;
    public bool RequiresReview => Options.Policy == FilenameConflictPolicy.AskOnce && ConflictingCount > 0;
    public CopyExportPlan Confirm(bool authorizeOverwrite = false)
    {
        if (Entries.Any(e => e.Action == CopyDisposition.Overwrite) && !authorizeOverwrite)
            throw new InvalidOperationException("Explicit overwrite confirmation is required.");
        return this with { Confirmed = true, OverwriteAuthorized = authorizeOverwrite };
    }
}

public sealed record CopyExportResult(string PhotoId, string OriginalFilename, string OriginalRelativePath,
    string RequestedDestination, string PlannedDestination, string? ActualDestination, string Status,
    bool Renamed = false, bool Overwritten = false, string? Sha256 = null, string? Error = null,
    CopyDisposition PlannedAction = CopyDisposition.Copy)
{
    public bool RuntimeDifference => ActualDestination is not null && ActualDestination != PlannedDestination ||
        PlannedAction == CopyDisposition.Skip && Status != "Skipped" ||
        PlannedAction is CopyDisposition.Copy or CopyDisposition.Rename or CopyDisposition.Overwrite && Status != "Copied" ||
        Status == "Copied" && PlannedAction != CopyDisposition.Ask && (PlannedAction == CopyDisposition.Overwrite) != Overwritten;
}

public sealed record CopyExportReport(IReadOnlyList<CopyExportResult> Entries, string? ManifestPath = null)
{
    public int Copied => Entries.Count(e => e.Status == "Copied");
    public int Renamed => Entries.Count(e => e.Status == "Copied" && e.Renamed);
    public int Skipped => Entries.Count(e => e.Status == "Skipped");
    public int Overwritten => Entries.Count(e => e.Status == "Copied" && e.Overwritten);
    public int Failed => Entries.Count(e => e.Status == "Failed");
    public int Cancelled => Entries.Count(e => e.Status == "Cancelled");
    public string Summary => $"Copied {Copied}; renamed {Renamed}; skipped {Skipped}; overwritten {Overwritten}; failed {Failed}; cancelled {Cancelled}.";
}
