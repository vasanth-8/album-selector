using AlbumSelector.Core;
using Microsoft.Data.Sqlite;

namespace AlbumSelector.Services;

public sealed class ProjectStore(string filePath) : IProjectStore
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private SqliteConnection? connection;
    public string FilePath { get; } = System.IO.Path.GetFullPath(filePath);
    private SqliteConnection Db => connection ?? throw new InvalidOperationException("Open a project first.");

    public async Task InitialiseAsync(CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
        connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = FilePath, Pooling = false }.ToString());
        await Db.OpenAsync(cancellationToken);
        int schemaVersion;
        using (var version = Db.CreateCommand())
        {
            version.CommandText = "PRAGMA user_version";
            schemaVersion = Convert.ToInt32(await version.ExecuteScalarAsync(cancellationToken));
            if (schemaVersion > 3)
                throw new NotSupportedException("This project was created by a newer Album Selector version. Update the application to open it safely.");
        }
        using var command = Db.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=FULL;
            PRAGMA foreign_keys=ON;
            CREATE TABLE IF NOT EXISTS sources(id TEXT PRIMARY KEY,name TEXT NOT NULL,location TEXT NOT NULL,kind TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS photos(
              id TEXT PRIMARY KEY,source_id TEXT NOT NULL,path TEXT NOT NULL,relative_path TEXT NOT NULL,
              size INTEGER NOT NULL,modified TEXT NOT NULL,capture TEXT,width INTEGER,height INTEGER,camera TEXT,
              selected INTEGER NOT NULL DEFAULT 0,favourite INTEGER NOT NULL DEFAULT 0,rejected INTEGER NOT NULL DEFAULT 0,
              rating INTEGER NOT NULL DEFAULT 0,category TEXT NOT NULL DEFAULT '',tags TEXT NOT NULL DEFAULT '',
              colour TEXT NOT NULL DEFAULT '',selection_order INTEGER NOT NULL DEFAULT 0,hash TEXT,drive_id TEXT,
              resource_key TEXT,thumbnail_url TEXT,duplicate_group TEXT,similar_group TEXT,quality REAL,reason TEXT,
              UNIQUE(source_id,relative_path));
            CREATE INDEX IF NOT EXISTS ix_photos_selected ON photos(selected,selection_order);
            CREATE INDEX IF NOT EXISTS ix_photos_source ON photos(source_id,relative_path);
            CREATE INDEX IF NOT EXISTS ix_photos_category ON photos(category);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
        Db.CreateFunction<string, string>("normalise_category", PhotoLabels.Category);
        Db.CreateFunction<string, string>("normalise_tags", PhotoLabels.Tags);
        using (var labels = Db.CreateCommand())
        {
            labels.CommandText = "UPDATE photos SET category=normalise_category(category),tags=normalise_tags(tags) WHERE category<>normalise_category(category) OR tags<>normalise_tags(tags)";
            await labels.ExecuteNonQueryAsync(cancellationToken);
        }
        if (schemaVersion < 2)
        {
            using var migration = Db.BeginTransaction(); using var migrate = Db.CreateCommand(); migrate.Transaction = migration;
            migrate.CommandText = "ALTER TABLE photos ADD COLUMN analysis TEXT NOT NULL DEFAULT ''; ALTER TABLE photos ADD COLUMN manual_best INTEGER NOT NULL DEFAULT 0; PRAGMA user_version=2;";
            await migrate.ExecuteNonQueryAsync(cancellationToken); await migration.CommitAsync(cancellationToken);
        }
        if (schemaVersion < 3)
        {
            using var migration = Db.BeginTransaction(); using var migrate = Db.CreateCommand(); migrate.Transaction = migration;
            migrate.CommandText = "CREATE TABLE IF NOT EXISTS excluded_folders(source_id TEXT NOT NULL,relative_path TEXT NOT NULL,PRIMARY KEY(source_id,relative_path)); PRAGMA user_version=3;";
            await migrate.ExecuteNonQueryAsync(cancellationToken); await migration.CommitAsync(cancellationToken);
        }
    }

    private async Task WithGate(Func<Task> work, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try { await work(); } finally { gate.Release(); }
    }

    public Task AddSourceAsync(PhotoSource source, CancellationToken cancellationToken = default) => WithGate(async () =>
    {
        using var cmd = Db.CreateCommand();
        cmd.CommandText = "INSERT INTO sources VALUES($id,$name,$location,$kind) ON CONFLICT(id) DO UPDATE SET name=$name,location=$location,kind=$kind";
        cmd.Parameters.AddWithValue("$id", source.Id); cmd.Parameters.AddWithValue("$name", source.Name);
        cmd.Parameters.AddWithValue("$location", source.Location); cmd.Parameters.AddWithValue("$kind", source.Kind);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }, cancellationToken);

    public Task UpsertPhotosAsync(IEnumerable<Photo> photos, CancellationToken cancellationToken = default) => WithGate(async () =>
    {
        var excluded = await ReadExcludedCoreAsync(cancellationToken);
        using var tx = Db.BeginTransaction();
        foreach (var p in photos)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (excluded.Any(folder => folder.Contains(p))) continue;
            using var cmd = Db.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO photos(id,source_id,path,relative_path,size,modified,capture,width,height,camera,drive_id,resource_key,thumbnail_url)
                VALUES($id,$source,$path,$relative,$size,$modified,$capture,$width,$height,$camera,$drive,$key,$thumb)
                ON CONFLICT(source_id,relative_path) DO UPDATE SET path=$path,size=$size,modified=$modified,capture=$capture,
                width=$width,height=$height,camera=$camera,drive_id=$drive,resource_key=$key,thumbnail_url=$thumb,
                hash=CASE WHEN photos.size=$size AND photos.modified=$modified THEN hash ELSE NULL END,
                duplicate_group=CASE WHEN photos.size=$size AND photos.modified=$modified THEN duplicate_group ELSE NULL END,
                similar_group=CASE WHEN photos.size=$size AND photos.modified=$modified THEN similar_group ELSE NULL END,
                quality=CASE WHEN photos.size=$size AND photos.modified=$modified THEN quality ELSE NULL END,
                analysis=CASE WHEN photos.size=$size AND photos.modified=$modified THEN analysis ELSE '' END
                """;
            cmd.Parameters.AddWithValue("$id", p.Id); cmd.Parameters.AddWithValue("$source", p.SourceId);
            cmd.Parameters.AddWithValue("$path", p.Path); cmd.Parameters.AddWithValue("$relative", p.RelativePath);
            cmd.Parameters.AddWithValue("$size", p.Size); cmd.Parameters.AddWithValue("$modified", p.ModifiedUtc.ToString("O"));
            cmd.Parameters.AddWithValue("$capture", (object?)p.CaptureUtc?.ToString("O") ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$width", p.Width); cmd.Parameters.AddWithValue("$height", p.Height);
            cmd.Parameters.AddWithValue("$camera", p.Camera); cmd.Parameters.AddWithValue("$drive", (object?)p.DriveId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$key", (object?)p.ResourceKey ?? DBNull.Value); cmd.Parameters.AddWithValue("$thumb", (object?)p.ThumbnailUrl ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        await tx.CommitAsync(cancellationToken);
    }, cancellationToken);

    private async Task<List<PhotoFolderScope>> ReadExcludedCoreAsync(CancellationToken ct)
    {
        var result = new List<PhotoFolderScope>(); using var command = Db.CreateCommand();
        command.CommandText = "SELECT source_id,relative_path FROM excluded_folders";
        using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) result.Add(new(reader.GetString(0), reader.GetString(1)));
        return result;
    }
    public Task ReparentSourceAsync(PhotoSource child, PhotoSource parent, string prefix, CancellationToken ct = default) => WithGate(async () =>
    {
        if (child.Id == parent.Id) return;
        string start = prefix.Length == 0 ? "" : prefix.TrimEnd('/') + "/";
        using var transaction = Db.BeginTransaction();
        using var command = Db.CreateCommand(); command.Transaction = transaction;
        command.CommandText = """
            UPDATE photos SET source_id=$parent,relative_path=$prefix || relative_path WHERE source_id=$child;
            INSERT OR IGNORE INTO excluded_folders SELECT $parent,$prefix || relative_path FROM excluded_folders WHERE source_id=$child;
            DELETE FROM excluded_folders WHERE source_id=$child;
            DELETE FROM sources WHERE id=$child;
            """;
        command.Parameters.AddWithValue("$parent", parent.Id); command.Parameters.AddWithValue("$child", child.Id); command.Parameters.AddWithValue("$prefix", start);
        await command.ExecuteNonQueryAsync(ct); await transaction.CommitAsync(ct);
    }, ct);
    public async Task<Photo[]> FilterIncludedAsync(IEnumerable<Photo> photos, CancellationToken ct = default)
    {
        List<PhotoFolderScope> excluded = [];
        await WithGate(async () => excluded = await ReadExcludedCoreAsync(ct), ct);
        return photos.Where(photo => !excluded.Any(folder => folder.Contains(photo))).ToArray();
    }
    public async Task<string> RemoveFolderAsync(PhotoFolderScope folder, CancellationToken ct = default)
    {
        string backup = ExportService.UniquePath(Path.Combine(Path.GetDirectoryName(FilePath)!, Path.GetFileNameWithoutExtension(FilePath) + ".before-removal.albumproject"));
        await BackupAsync(backup, ct);
        var ids = (await ReadPhotosAsync(ct)).Where(folder.Contains).Select(p => p.Id).ToArray();
        await WithGate(async () =>
        {
            using var transaction = Db.BeginTransaction();
            foreach (string id in ids)
            {
                using var command = Db.CreateCommand(); command.Transaction = transaction;
                command.CommandText = "DELETE FROM photos WHERE id=$id"; command.Parameters.AddWithValue("$id", id); await command.ExecuteNonQueryAsync(ct);
            }
            using var scope = Db.CreateCommand(); scope.Transaction = transaction;
            scope.Parameters.AddWithValue("$source", folder.SourceId);
            if (folder.RelativePath.Length == 0)
                scope.CommandText = "DELETE FROM excluded_folders WHERE source_id=$source; DELETE FROM sources WHERE id=$source";
            else
            {
                scope.CommandText = "INSERT OR IGNORE INTO excluded_folders VALUES($source,$path)";
                scope.Parameters.AddWithValue("$path", folder.RelativePath);
            }
            await scope.ExecuteNonQueryAsync(ct); await transaction.CommitAsync(ct);
        }, ct);
        return backup;
    }

    public async Task<IReadOnlyList<PhotoSource>> ReadSourcesAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<PhotoSource>();
        await WithGate(async () =>
        {
            using var cmd = Db.CreateCommand(); cmd.CommandText = "SELECT id,name,location,kind FROM sources";
            using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await r.ReadAsync(cancellationToken)) result.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3)));
        }, cancellationToken);
        return result;
    }

    public async Task<IReadOnlyList<Photo>> ReadPhotosAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<Photo>();
        await WithGate(async () =>
        {
            using var cmd = Db.CreateCommand(); cmd.CommandText = "SELECT p.*,s.name FROM photos p JOIN sources s ON s.id=p.source_id";
            using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await r.ReadAsync(cancellationToken))
            {
                string S(int n) => r.IsDBNull(n) ? "" : r.GetString(n);
                result.Add(new Photo
                {
                    Id = S(0),
                    SourceId = S(1),
                    Path = S(2),
                    RelativePath = S(3),
                    Size = r.GetInt64(4),
                    ModifiedUtc = DateTime.Parse(S(5), null, System.Globalization.DateTimeStyles.RoundtripKind),
                    CaptureUtc = r.IsDBNull(6) ? null : DateTime.Parse(S(6), null, System.Globalization.DateTimeStyles.RoundtripKind),
                    Width = r.GetInt32(7),
                    Height = r.GetInt32(8),
                    Camera = S(9),
                    IsSelected = r.GetBoolean(10),
                    IsFavourite = r.GetBoolean(11),
                    IsRejected = r.GetBoolean(12),
                    Rating = r.GetInt32(13),
                    Category = S(14),
                    Tags = S(15),
                    Colour = S(16),
                    SelectionOrder = r.GetInt64(17),
                    ContentHash = r.IsDBNull(18) ? null : S(18),
                    DriveId = r.IsDBNull(19) ? null : S(19),
                    ResourceKey = r.IsDBNull(20) ? null : S(20),
                    ThumbnailUrl = r.IsDBNull(21) ? null : S(21),
                    DuplicateGroup = r.IsDBNull(22) ? null : S(22),
                    SimilarGroup = r.IsDBNull(23) ? null : S(23),
                    Quality = r.IsDBNull(24) ? null : r.GetDouble(24),
                    AnalysisReason = S(25),
                    AnalysisJson = S(26),
                    BestShotOverride = r.GetBoolean(27),
                    SourceName = S(28)
                });
            }
        }, cancellationToken);
        return result;
    }

    public Task SaveReviewAsync(IEnumerable<Photo> photos, CancellationToken cancellationToken = default) => WithGate(async () =>
    {
        using var tx = Db.BeginTransaction();
        foreach (var p in photos)
        {
            using var cmd = Db.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = """
                UPDATE photos SET selected=$s,favourite=$f,rejected=$r,rating=$rating,category=$category,tags=$tags,colour=$colour,
                selection_order=$order,hash=$hash,duplicate_group=$dup,similar_group=$similar,quality=$quality,reason=$reason,analysis=$analysis,manual_best=$manual WHERE id=$id
                """;
            cmd.Parameters.AddWithValue("$id", p.Id); cmd.Parameters.AddWithValue("$s", p.IsSelected);
            cmd.Parameters.AddWithValue("$f", p.IsFavourite); cmd.Parameters.AddWithValue("$r", p.IsRejected);
            cmd.Parameters.AddWithValue("$rating", Math.Clamp(p.Rating, 0, 5)); cmd.Parameters.AddWithValue("$category", p.Category);
            cmd.Parameters.AddWithValue("$tags", PhotoLabels.Tags(p.Tags)); cmd.Parameters.AddWithValue("$colour", p.Colour);
            cmd.Parameters.AddWithValue("$order", p.SelectionOrder); cmd.Parameters.AddWithValue("$hash", (object?)p.ContentHash ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$dup", (object?)p.DuplicateGroup ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$similar", (object?)p.SimilarGroup ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$quality", (object?)p.Quality ?? DBNull.Value); cmd.Parameters.AddWithValue("$reason", p.AnalysisReason);
            cmd.Parameters.AddWithValue("$analysis", p.AnalysisJson); cmd.Parameters.AddWithValue("$manual", p.BestShotOverride);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        await tx.CommitAsync(cancellationToken);
    }, cancellationToken);

    public Task BackupAsync(string destination, CancellationToken cancellationToken = default) => WithGate(async () =>
    {
        if (System.IO.Path.GetFullPath(destination).Equals(FilePath, StringComparison.OrdinalIgnoreCase)) throw new IOException("Choose a different project path.");
        if (File.Exists(destination)) throw new IOException("Choose a new backup filename; existing files are never overwritten.");
        using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destination, Pooling = false }.ToString());
        await target.OpenAsync(cancellationToken); Db.BackupDatabase(target);
    }, cancellationToken);

    public Task RebindSourceFilesAsync(PhotoSource expected, string location, IReadOnlyList<PreparedRelink> files, CancellationToken ct = default) => WithGate(async () =>
    {
        if (files.Count == 0 || files.Select(f => f.Expected.Id).Distinct().Count() != files.Count) throw new ArgumentException("Relink requires distinct matched photographs.");
        using var tx = Db.BeginTransaction();
        using (var source = Db.CreateCommand())
        {
            source.Transaction = tx;
            source.CommandText = "UPDATE sources SET location=$location,kind=$kind WHERE id=$id AND location=$expected AND kind NOT LIKE 'drive%'";
            source.Parameters.AddWithValue("$location", location); source.Parameters.AddWithValue("$id", expected.Id);
            source.Parameters.AddWithValue("$expected", expected.Location); source.Parameters.AddWithValue("$kind", expected.Id == "mobile-imports" ? "local" : "mobile-folder");
            if (await source.ExecuteNonQueryAsync(ct) != 1) throw new IOException("The source changed during relinking. Reopen the folder chooser and retry.");
        }
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            using var update = Db.CreateCommand(); update.Transaction = tx;
            // Review columns and identity are deliberately preserved, including concurrent review edits.
            update.CommandText = "UPDATE photos SET path=$path,size=$size,hash=$hash WHERE id=$id AND source_id=$source AND relative_path=$relative AND path=$old";
            update.Parameters.AddWithValue("$path", file.Path); update.Parameters.AddWithValue("$size", file.Size); update.Parameters.AddWithValue("$hash", file.Hash);
            update.Parameters.AddWithValue("$id", file.Expected.Id); update.Parameters.AddWithValue("$source", expected.Id);
            update.Parameters.AddWithValue("$relative", file.Expected.RelativePath); update.Parameters.AddWithValue("$old", file.Expected.Path);
            if (await update.ExecuteNonQueryAsync(ct) != 1) throw new IOException("A saved photograph changed during relinking. No paths were updated.");
        }
        await tx.CommitAsync(ct);
    }, ct);

    public Task RelocateSourceAsync(string sourceId, string newRoot, CancellationToken cancellationToken = default) => WithGate(async () =>
    {
        newRoot = Path.GetFullPath(newRoot);
        if (!Directory.Exists(newRoot)) throw new DirectoryNotFoundException("Choose the new location of this source folder.");
        using var tx = Db.BeginTransaction();
        using var source = Db.CreateCommand(); source.Transaction = tx;
        source.CommandText = "UPDATE sources SET location=$location WHERE id=$id AND kind='local'";
        source.Parameters.AddWithValue("$location", newRoot); source.Parameters.AddWithValue("$id", sourceId);
        if (await source.ExecuteNonQueryAsync(cancellationToken) != 1) throw new IOException("Only an existing local source can be relocated.");
        var paths = new List<(string Id, string Path)>();
        using (var read = Db.CreateCommand())
        {
            read.Transaction = tx; read.CommandText = "SELECT id,relative_path FROM photos WHERE source_id=$id"; read.Parameters.AddWithValue("$id", sourceId);
            using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                string relative = reader.GetString(1).Replace('/', Path.DirectorySeparatorChar);
                string full = Path.GetFullPath(Path.Combine(newRoot, relative));
                string prefix = Path.TrimEndingDirectorySeparator(newRoot) + Path.DirectorySeparatorChar;
                if (Path.IsPathRooted(relative) || !full.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) throw new IOException("Project contains an unsafe relative path.");
                paths.Add((reader.GetString(0), full));
            }
        }
        foreach (var entry in paths)
        {
            using var update = Db.CreateCommand(); update.Transaction = tx;
            update.CommandText = "UPDATE photos SET path=$path WHERE id=$id";
            update.Parameters.AddWithValue("$path", entry.Path); update.Parameters.AddWithValue("$id", entry.Id);
            await update.ExecuteNonQueryAsync(cancellationToken);
        }
        await tx.CommitAsync(cancellationToken);
    }, cancellationToken);

    public Task SaveImageDimensionsAsync(Photo photo) => WithGate(async () =>
    {
        using var command = Db.CreateCommand(); command.CommandText = "UPDATE photos SET width=$width,height=$height WHERE id=$id";
        command.Parameters.AddWithValue("$id", photo.Id); command.Parameters.AddWithValue("$width", photo.Width); command.Parameters.AddWithValue("$height", photo.Height);
        await command.ExecuteNonQueryAsync();
    }, default);

    public Task RemoveDuplicatePhotoEntriesAsync(IEnumerable<string> ids) => WithGate(async () =>
    {
        using var transaction = Db.BeginTransaction();
        foreach (string id in ids)
        {
            using var command = Db.CreateCommand(); command.Transaction = transaction;
            command.CommandText = "DELETE FROM photos WHERE id=$id"; command.Parameters.AddWithValue("$id", id);
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }, default);

    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try { if (connection is not null) await connection.DisposeAsync(); connection = null; }
        finally { gate.Release(); }
        gate.Dispose();
    }
}
