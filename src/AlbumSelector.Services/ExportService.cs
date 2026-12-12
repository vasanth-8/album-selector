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

    private static string[] Values(Photo p, CategoryOptions options) =>
        [CategoryMapper.Map(p, options), p.Name, p.RelativePath, p.SourceName, p.Size.ToString(CultureInfo.InvariantCulture), p.Rating.ToString(), p.Tags];
    private static readonly string[] Headers = ["Category", "Filename", "Relative path", "Source", "Bytes", "Rating", "Tags"];

    public async Task FilenameListAsync(string destination, IReadOnlyList<Photo> photos, CategoryOptions options, CancellationToken ct = default)
    {
        RejectSourceDestination(destination, photos);
        if (File.Exists(destination)) throw new IOException("This output already exists. Choose a new filename.");
        string temp = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            switch (Path.GetExtension(destination).ToLowerInvariant())
            {
                case ".xlsx": await Task.Run(() => WriteExcel(temp, photos, options, ct), ct); break;
                case ".pdf": await Task.Run(() => WritePdf(temp, photos, options, false, ct), ct); break;
                case ".json":
                    await using (var output = File.Create(temp))
                        await JsonSerializer.SerializeAsync(output, new { version = 1, exportedUtc = DateTime.UtcNow, photos = photos.Select(p => new { p.Id, p.Name, p.RelativePath, p.SourceName, p.DriveId, p.SelectionOrder, category = CategoryMapper.Map(p, options), p.Rating, p.Tags }) }, cancellationToken: ct);
                    break;
                case ".csv":
                case ".txt":
                    await using (var writer = new StreamWriter(temp, false, new UTF8Encoding(true)))
                    {
                        bool csv = Path.GetExtension(destination).Equals(".csv", StringComparison.OrdinalIgnoreCase);
                        if (csv) await writer.WriteLineAsync(string.Join(',', Headers.Select(CsvCell)));
                        string? previous = null;
                        foreach (var p in photos)
                        {
                            ct.ThrowIfCancellationRequested();
                            string category = CategoryMapper.Map(p, options);
                            if (csv) await writer.WriteLineAsync(string.Join(',', Values(p, options).Select(CsvCell)));
                            else
                            {
                                if (category != previous) { await writer.WriteLineAsync($"\n[{(category.Length == 0 ? "Selected" : category)}]"); previous = category; }
                                await writer.WriteLineAsync(p.Name);
                            }
                        }
                    }
                    break;
                default: throw new NotSupportedException("Choose CSV, TXT, JSON, XLSX or PDF.");
            }
            File.Move(temp, destination, false);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public static void RejectSourceDestination(string destination, IEnumerable<Photo> photos)
    {
        string full = Path.GetFullPath(destination);
        RejectReparseAncestors(Path.GetDirectoryName(full)!);
        if (photos.Where(p => p.DriveId is null).Any(p => Path.GetFullPath(p.Path).Equals(full, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
            throw new IOException("An export cannot replace a source photograph.");
    }

    public static void RejectReparseAncestors(string path)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(path)); dir is not null; dir = dir.Parent)
            if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Choose an export folder without symbolic links or junctions.");
    }

    public async Task<IReadOnlyList<ExportEntry>> CopyOriginalsAsync(string destination, IReadOnlyList<Photo> photos, CategoryOptions options,
        IProgress<ExportProgress>? progress = null, CancellationToken ct = default, IPhotoSource? remote = null)
    {
        var root = Path.GetFullPath(destination);
        RejectReparseAncestors(root);
        Directory.CreateDirectory(root);
        var drive = new DriveInfo(Path.GetPathRoot(root)!);
        if (drive.IsReady && drive.AvailableFreeSpace < photos.Sum(p => p.Size)) throw new IOException("The destination has insufficient free space.");
        var report = new List<ExportEntry>();
        foreach (var p in photos)
        {
            ct.ThrowIfCancellationRequested();
            string folder = Path.Combine(root, CategoryMapper.Map(p, options).Replace('/', Path.DirectorySeparatorChar));
            string target = Path.Combine(folder, CategoryMapper.SafeSegment(p.Name));
            string? partial = null;
            try
            {
                RejectSourceDestination(target, photos);
                Directory.CreateDirectory(folder);
                target = UniquePath(target);
                partial = target + "." + Guid.NewGuid().ToString("N") + ".partial";
                await using var source = p.DriveId is null ? await new LocalPhotoSource().OpenOriginalAsync(p, ct) :
                    remote is not null ? await remote.OpenOriginalAsync(p, ct) : throw new IOException("Reconnect Google Drive before exporting this original.");
                byte[] hash;
                using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    await using var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, FileOptions.Asynchronous);
                    var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(131072);
                    try
                    {
                        int read;
                        while ((read = await source.ReadAsync(buffer, ct)) != 0)
                        { sha.AppendData(buffer.AsSpan(0, read)); await output.WriteAsync(buffer.AsMemory(0, read), ct); }
                    }
                    finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
                    await output.FlushAsync(ct);
                    output.Flush(true);
                    hash = sha.GetHashAndReset();
                }
                await using (var verification = File.OpenRead(partial))
                {
                    var actualHash = await SHA256.HashDataAsync(verification, ct);
                    if (!hash.SequenceEqual(actualHash)) throw new IOException("Export checksum verification failed.");
                }
                if (p.Size > 0 && new FileInfo(partial).Length != p.Size) throw new IOException("Source size changed or download is incomplete. Rescan before retrying.");
                File.SetLastWriteTimeUtc(partial, p.ModifiedUtc);
                File.Move(partial, target, false);
                report.Add(new(p.Id, target, "Copied and SHA-256 verified"));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or HttpRequestException)
            { report.Add(new(p.Id, target, "Failed", e.Message)); }
            finally { if (partial is not null && File.Exists(partial)) File.Delete(partial); }
            progress?.Report(new(report.Count, photos.Count, p.Name));
        }
        return report;
    }

    public static string UniquePath(string path)
    {
        string folder = Path.GetDirectoryName(path)!, stem = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
        int n = 2; string candidate = path;
        while (File.Exists(candidate) || Directory.Exists(candidate)) candidate = Path.Combine(folder, $"{stem} ({n++}){ext}");
        return candidate;
    }

    private static void WriteExcel(string path, IReadOnlyList<Photo> photos, CategoryOptions options, CancellationToken ct)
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
                writer.WriteEndElement(); writer.WriteElement(new AutoFilter { Reference = "A1:G1" }); writer.WriteEndElement();
            }
            sheets.Append(new Sheet { Id = wb.GetIdOfPart(part), SheetId = ++id, Name = name });
        }
        var groups = photos.GroupBy(p => CategoryMapper.Map(p, options)).ToArray();
        AddSheet("Summary", new[] { new[] { "Category", "Count" } }.Concat(groups.Select(g => new[] { g.Key, g.Count().ToString() })));
        foreach (var group in groups) AddSheet(group.Key, new[] { Headers }.Concat(group.Select(p => Values(p, options))));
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
