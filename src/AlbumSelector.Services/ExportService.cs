using AlbumSelector.Core;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using SkiaSharp;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AlbumSelector.Services;

public sealed class ExportService
{
    public static string CsvCell(string value)
    {
        var trimmed = value.AsSpan().TrimStart();
        if (trimmed.Length > 0 && "=+-@\t\r".Contains(trimmed[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public static string ReportCategory(Photo photo, CategoryOptions options)
    {
        string category = options.Mode == CategoryMode.Flat
            ? (!string.IsNullOrWhiteSpace(photo.Category) ? CategoryMapper.Map(photo, new(CategoryMode.Manual)) : CategoryMapper.Map(photo, new(CategoryMode.ParentFolder)))
            : CategoryMapper.Map(photo, options);
        if (options.Mode is CategoryMode.Hierarchy or CategoryMode.FirstLevel or CategoryMode.FirstTwoLevels or CategoryMode.Depth or CategoryMode.JoinedFolders && category.Length == 0 && photo.Folder.Length == 0 && photo.SourceId != "mobile-imports" && photo.SourceName != photo.Name)
            category = CategoryMapper.Map(photo, new(CategoryMode.Source));
        return category.Length == 0 ? "Uncategorised" : category;
    }
    private static string[] Values(Photo p, CategoryOptions options) =>
        [ReportCategory(p, options), p.Name, p.RelativePath, p.SourceName, p.Size.ToString(CultureInfo.InvariantCulture), p.Rating.ToString(), p.Tags];
    private static readonly string[] Headers = ["Category", "Filename", "Relative path", "Source", "Bytes", "Rating", "Tags"];

    private static string[] ReportHeaders(CategoryOptions options, bool detailed) => detailed ? Headers : options.Mode == CategoryMode.Flat ? ["Filename"] : ["Category", "Filename"];
    private static string[] ReportValues(Photo photo, CategoryOptions options, bool detailed) => detailed ? Values(photo, options) : options.Mode == CategoryMode.Flat ? [photo.Name] : [ReportCategory(photo, options), photo.Name];

    public async Task FilenameListAsync(string destination, IReadOnlyList<Photo> photos, CategoryOptions options, CancellationToken ct = default, bool includeMetadata = true, bool overwrite = false)
    {
        RejectSourceDestination(destination, photos);
        if (!overwrite && File.Exists(destination)) throw new IOException("This output already exists. Confirm replacement or choose a new filename.");
        string temp = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            switch (Path.GetExtension(destination).ToLowerInvariant())
            {
                case ".xlsx": await Task.Run(() => WriteExcel(temp, photos, options, ct, includeMetadata), ct); break;
                case ".pdf": await Task.Run(() => WritePdf(temp, photos, options, false, ct), ct); break;
                case ".json":
                    if (!includeMetadata)
                    {
                        await using var simple = File.Create(temp);
                        await JsonSerializer.SerializeAsync(simple, new { version = 1, photos = photos.Select(p => ReportHeaders(options, false).Zip(ReportValues(p, options, false)).ToDictionary(pair => pair.First, pair => pair.Second)) }, cancellationToken: ct);
                        break;
                    }
                    await using (var output = File.Create(temp))
                        await JsonSerializer.SerializeAsync(output, new { version = 1, exportedUtc = DateTime.UtcNow, photos = photos.Select(p => new { p.Id, p.Name, p.RelativePath, p.SourceName, p.DriveId, p.SelectionOrder, category = ReportCategory(p, options), p.Rating, p.Tags }) }, cancellationToken: ct);
                    break;
                case ".csv":
                case ".txt":
                    await using (var writer = new StreamWriter(temp, false, new UTF8Encoding(true)))
                    {
                        bool csv = Path.GetExtension(destination).Equals(".csv", StringComparison.OrdinalIgnoreCase);
                        if (csv) await writer.WriteLineAsync(string.Join(',', ReportHeaders(options, includeMetadata).Select(CsvCell)));
                        string? previous = null;
                        foreach (var p in photos)
                        {
                            ct.ThrowIfCancellationRequested();
                            string category = CategoryMapper.Map(p, options);
                            if (csv) await writer.WriteLineAsync(string.Join(',', ReportValues(p, options, includeMetadata).Select(CsvCell)));
                            else
                            {
                                if (category != previous && (includeMetadata || category.Length > 0)) { await writer.WriteLineAsync($"\n[{(category.Length == 0 ? "Selected" : category)}]"); previous = category; }
                                await writer.WriteLineAsync(p.Name);
                            }
                        }
                    }
                    break;
                default: throw new NotSupportedException("Choose CSV, TXT, JSON, XLSX or PDF.");
            }
            ct.ThrowIfCancellationRequested();
            File.Move(temp, destination, overwrite);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public async Task ContactSheetAsync(string destination, IReadOnlyList<Photo> photos, CategoryOptions options, CancellationToken ct = default, bool overwrite = false)
    {
        RejectSourceDestination(destination, photos);
        if (!overwrite && File.Exists(destination)) throw new IOException("This output already exists. Confirm replacement or choose a new filename.");
        string temp = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            await Task.Run(() => WritePdf(temp, photos, options, true, ct), ct);
            ct.ThrowIfCancellationRequested(); File.Move(temp, destination, overwrite);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    // Storage providers may open an existing document without truncating its old bytes.
    public static async Task ReplaceStreamContentsAsync(Stream input, Stream output, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (output.CanSeek) { output.Position = 0; output.SetLength(0); }
        await input.CopyToAsync(output, ct); await output.FlushAsync(ct);
    }

    public static string NormalizeExportPath(string path)
    {
        string full = Path.GetFullPath(path);
        if (!OperatingSystem.IsMacOS()) return full;
        // macOS exposes these OS-owned root aliases. Normalize only their verified
        // built-in targets; user-created symlinks below them remain forbidden.
        foreach (string alias in new[] { "/var", "/tmp", "/etc" })
        {
            if (full != alias && !full.StartsWith(alias + "/", StringComparison.Ordinal)) continue;
            string expected = "/private" + alias;
            if (new DirectoryInfo(alias).ResolveLinkTarget(true)?.FullName == expected)
                return expected + full[alias.Length..];
        }
        return full;
    }

    public static void RejectSourceDestination(string destination, IEnumerable<Photo> photos)
    {
        string full = NormalizeExportPath(destination);
        RejectReparseAncestors(Path.GetDirectoryName(full)!);
        if (photos.Where(p => p.DriveId is null).Any(p => NormalizeExportPath(p.Path).Equals(full, OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
            throw new IOException("An export cannot replace a source photograph.");
    }

    public static void RejectReparseAncestors(string path)
    {
        for (var dir = new DirectoryInfo(NormalizeExportPath(path)); dir is not null; dir = dir.Parent)
            if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Choose an export folder without symbolic links or junctions.");
    }

    public async Task<IReadOnlyList<ExportEntry>> CopyOriginalsAsync(string destination, IReadOnlyList<Photo> photos, CategoryOptions options,
        IProgress<ExportProgress>? progress = null, CancellationToken ct = default, IPhotoSource? remote = null,
        CopyConflictOptions? conflicts = null)
    {
        var plan = await CopyExportPlanner.PlanAsync(destination, photos, options, conflicts, remote: remote, ct: ct);
        var report = await PlannedCopyExporter.ExecuteAsync(plan, remote, progress, ct: ct);
        return report.Entries.Select(e => new ExportEntry(e.PhotoId, e.ActualDestination is null ? "" : Path.Combine(destination, e.ActualDestination),
            e.Status, e.Error)).ToArray();
    }
    public static string UniquePath(string path)
    {
        string folder = Path.GetDirectoryName(path)!, stem = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
        int n = 2; string candidate = path;
        while (File.Exists(candidate) || Directory.Exists(candidate)) candidate = Path.Combine(folder, $"{stem} ({n++}){ext}");
        return candidate;
    }

    private static void WriteExcel(string path, IReadOnlyList<Photo> photos, CategoryOptions options, CancellationToken ct, bool includeMetadata = true)
    {
        using var doc = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
        var wb = doc.AddWorkbookPart(); wb.Workbook = new Workbook();
        var sheets = wb.Workbook.AppendChild(new Sheets());
        uint id = 0; var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddSheet(string title, IEnumerable<string[]> rows)
        {
            var safe = new string(title.Select(c => "[]:*?/\\".Contains(c) ? '_' : c).ToArray()).Trim('\'');
            if (safe.Length == 0) safe = "Selected";
            safe = safe[..Math.Min(safe.Length, 28)];
            string name = safe; int n = 2;
            while (!used.Add(name)) name = safe[..Math.Min(safe.Length, 25)] + " " + n++;
            var part = wb.AddNewPart<WorksheetPart>();
            using (var writer = OpenXmlWriter.Create(part))
            {
                writer.WriteStartElement(new Worksheet());
                writer.WriteElement(new SheetViews(new SheetView(new Pane { VerticalSplit = 1, TopLeftCell = "A2", State = PaneStateValues.Frozen, ActivePane = PaneValues.BottomLeft }) { WorkbookViewId = 0 }));
                writer.WriteElement(new Columns(new Column { Min = 1, Max = 7, Width = 28, CustomWidth = true }));
                writer.WriteStartElement(new SheetData());
                foreach (var row in rows)
                {
                    ct.ThrowIfCancellationRequested(); writer.WriteStartElement(new Row());
                    foreach (var value in row) writer.WriteElement(new Cell(new InlineString(new Text(value) { Space = SpaceProcessingModeValues.Preserve })) { DataType = CellValues.InlineString });
                    writer.WriteEndElement();
                }
                writer.WriteEndElement(); writer.WriteElement(new AutoFilter { Reference = $"A1:{(char)('A' + ReportHeaders(options, includeMetadata).Length - 1)}1" }); writer.WriteEndElement();
            }
            sheets.Append(new Sheet { Id = wb.GetIdOfPart(part), SheetId = ++id, Name = name });
        }
        var groups = photos.GroupBy(p => options.Mode == CategoryMode.Flat && !includeMetadata ? "" : ReportCategory(p, options)).ToArray();
        if (includeMetadata || options.Mode != CategoryMode.Flat)
            AddSheet("Summary", new[] { new[] { "Category", "Count" } }.Concat(groups.Select(g => new[] { g.Key, g.Count().ToString() })));
        foreach (var group in groups) AddSheet(group.Key, new[] { ReportHeaders(options, includeMetadata) }.Concat(group.Select(p => ReportValues(p, options, includeMetadata))));
        wb.Workbook.Save();
    }

    public static void WritePdf(string path, IReadOnlyList<Photo> photos, CategoryOptions options, bool contactSheet, CancellationToken ct)
    {
        using var document = SKDocument.CreatePdf(path);
        using var typeface = SKTypeface.FromFamilyName("Arial");
        using var font = new SKFont(typeface, 10);
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        SKCanvas? page = null; int number = 0; float y = 0;
        void NewPage()
        {
            if (page is not null) document.EndPage();
            page = document.BeginPage(595, 842); page.Clear(SKColors.White);
            page.DrawText($"Album Selector · Selected photographs · {++number}", 32, 30, font, paint); y = 60;
        }
        NewPage();
        string? previous = null; int col = 0;
        foreach (var p in photos)
        {
            ct.ThrowIfCancellationRequested(); string category = CategoryMapper.Map(p, options);
            if (category != previous)
            {
                if (col != 0) { col = 0; y += 158; }
                if (y > 650) NewPage();
                page!.DrawText(category.Length == 0 ? "Selected" : category, 32, y, font, paint); y += 24; previous = category;
            }
            if (contactSheet)
            {
                if (y > 650) NewPage();
                float x = 32 + col * 178;
                try { using var bitmap = ImageService.Decode(p.Path, 320); page!.DrawBitmap(bitmap, SKRect.Create(x, y, 165, 120), paint); }
                catch (Exception e) when (e is IOException or NotSupportedException) { page!.DrawText("Preview unavailable", x, y + 60, font, paint); }
                page!.DrawText(p.Name.Length > 25 ? p.Name[..22] + "…" : p.Name, x, y + 138, font, paint);
                if (++col == 3) { col = 0; y += 158; }
            }
            else
            {
                if (y > 800) NewPage();
                page!.DrawText(p.Name, 40, y, font, paint); y += 16;
            }
        }
        document.EndPage(); document.Close();
    }
}
