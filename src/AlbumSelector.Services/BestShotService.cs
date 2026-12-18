using AlbumSelector.Core;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;
using System.Numerics;
using System.Security.Cryptography;

namespace AlbumSelector.Services;

public sealed record FaceFeature(SKRect Box, SKPoint[] Landmarks, float Confidence, float[] Embedding);
public sealed record PhotoFeatures(Photo Photo, ulong Hash, float[] Scene, IReadOnlyList<FaceFeature> Faces, double Sharpness, double Exposure)
{
    public float[] SceneEmbedding { get; init; } = [];
    public IReadOnlyList<SubjectFeature> Subjects { get; init; } = [];
    public ContentAssessment? Content { get; init; }
}
public sealed record BestShotGroup(string Id, IReadOnlyList<Photo> Photos, Photo Recommendation, string Reason);
public sealed record BestShotAnalysis(IReadOnlyList<BestShotGroup> Groups, IReadOnlyList<PhotoAssessment> Assessments,
    IReadOnlyList<PhotoAssessment> Standalone, IReadOnlyList<string> Failures, IReadOnlyList<string> Diagnostics);

public sealed class BestShotService(string modelDirectory)
{
    private const string Detector = "face_detection_yunet_2023mar.onnx";
    private const string Recognizer = "face_recognition_sface_2021dec_int8.onnx";
    private static readonly Dictionary<string, string> Checksums = new()
    {
        [Detector] = "8F2383E4DD3CFBB4553EA8718107FC0423210DC964F9F4280604804ED2552FA4",
        [Recognizer] = "2B0E941E6F16CC048C20AEE0C8E31F569118F65D702914540F7BFDC14048D78A"
    };
    public void VerifyModels()
    {
        foreach (var (file, checksum) in Checksums)
        {
            string path = Path.Combine(modelDirectory, file);
            if (!File.Exists(path)) throw new FileNotFoundException("Best Shot models are not installed. Run download_models.bat then rebuild the application.");
            using var stream = File.OpenRead(path);
            if (Convert.ToHexString(SHA256.HashData(stream)) != checksum) throw new IOException($"Model checksum failed: {file}. Download verified models again.");
        }
    }

    public async Task<IReadOnlyList<BestShotGroup>> AnalyseAsync(IReadOnlyList<Photo> photos, IProgress<ExportProgress>? progress, CancellationToken ct) =>
        (await AnalyseDetailedAsync(photos, new BestShotOptions(), progress, ct)).Groups;

    public async Task<BestShotAnalysis> AnalyseDetailedAsync(IReadOnlyList<Photo> photos, BestShotOptions options,
        IProgress<ExportProgress>? progress = null, CancellationToken ct = default, IPhotoSource? remote = null)
    {
        options.Validate();
        using var contentModels = new ContentModels(modelDirectory, options);
        AdaptiveInference? detector = null, recognizer = null;
        var assessments = new List<PhotoAssessment>(); var failures = new List<string>(); var diagnostics = new List<string>();
        var grouping = new CandidateGrouping(options); int count = 0;
        var repeatedSizes = photos.GroupBy(p => p.Size).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        try
        {
            foreach (var p in photos.OrderBy(p => p.SourceId).ThenBy(p => options.GroupAcrossFolders ? "" : p.Folder).ThenBy(p => p.CaptureUtc ?? p.ModifiedUtc).ThenBy(p => p.Name, NaturalComparer.Instance))
            {
                ct.ThrowIfCancellationRequested();
                if (options.Mode != AnalysisMode.GeneralQuality) { p.SimilarGroup = null; p.DuplicateGroup = null; }
                string originalPath = p.Path; RemotePhotoStaging? staging = null;
                try
                {
                    if (p.DriveId is not null)
                    {
                        if (remote is null) throw new NotSupportedException("Connect the Drive source before analysing remote photographs.");
                        staging = await RemotePhotoStaging.CreateAsync(p, remote, ct); p.Path = staging.Path;
                    }
                    using var bitmap = ImageService.Decode(p.Path, 640);
                    LocalPhotoSource.ReadMetadata(p);
                    using (var source = File.OpenRead(p.Path)) using (var codec = SKCodec.Create(source))
                        if (codec is not null) { p.Width = codec.Info.Width; p.Height = codec.Info.Height; }
                    bool detectContent = options.Mode != AnalysisMode.GeneralQuality;
                    string? exactHash = null;
                    if (detectContent && repeatedSizes.Contains(p.Size))
                    {
                        // Hash the already-staged original; never request a second Drive download.
                        await using var original = File.OpenRead(p.Path);
                        exactHash = Convert.ToHexString(await SHA256.HashDataAsync(original, ct));
                        p.ContentHash = exactHash;
                    }
                    var objects = detectContent ? contentModels.Detect(bitmap) : [];
                    var semantic = detectContent ? contentModels.Embed(bitmap) : null;
                    var faces = new List<FaceFeature>();
                    var preliminary = ContentFeatures.Classify(objects, 0, semantic, detectContent);
                    bool facesRequested = options.Mode == AnalysisMode.HumanFocused || (options.Mode == AnalysisMode.Automatic && preliminary.Humans != HumanPresence.NoHumanEvidence);
                    if (facesRequested)
                    {
                        if (detector is null) { ContentModels.Verify(Path.Combine(modelDirectory, Detector), Checksums[Detector]); detector = new(Path.Combine(modelDirectory, Detector), options.Hardware); }
                        faces = Detect(detector, () =>
                        {
                            if (recognizer is null) { ContentModels.Verify(Path.Combine(modelDirectory, Recognizer), Checksums[Recognizer]); recognizer = new(Path.Combine(modelDirectory, Recognizer), options.Hardware); }
                            return recognizer;
                        }, bitmap, ct);
                    }
                    var content = ContentFeatures.Classify(objects, faces.Count, semantic, detectContent);
                    var regions = objects.Where(o => o.ClassId is not (24 or 27) && o.Confidence >= (o.ClassId == 0 ? .55 : .45))
                        .OrderBy(o => o.ClassId is 13 or 56 or 57 or 59 or 60 ? 1 : 0)
                        .ThenByDescending(o => o.Box.Width * o.Box.Height).Take(4).ToArray();
                    SKRect? subject = regions.FirstOrDefault()?.Box ?? ContentFeatures.SalientRegion(bitmap);
                    var quality = QualityAnalyzer.Assess(bitmap, p.Width, p.Height, subject, faces, options);
                    var subjectFeatures = new List<SubjectFeature>();
                    if (detectContent)
                    {
                        foreach (var region in regions)
                        {
                            // Detector boxes can shift between near-identical JPEG/PNG encodings. A bounded
                            // context margin keeps descriptors stable while retaining subject-specific checks.
                            var box = region.Box;
                            var context = SKRect.Create(box.Left - box.Width * .2f, box.Top - box.Height * .2f, box.Width * 1.4f, box.Height * 1.4f);
                            ct.ThrowIfCancellationRequested(); using var crop = ContentFeatures.Crop(bitmap, context);
                            subjectFeatures.Add(new(region.Label, region.Box, contentModels.Embed(crop).Embedding, ContentFeatures.Appearance(crop), Describe(crop).Hash));
                        }
                        if (subjectFeatures.Count == 0)
                        {
                            using var crop = ContentFeatures.Crop(bitmap, subject ?? SKRect.Create(bitmap.Width, bitmap.Height));
                            subjectFeatures.Add(new("salient subject", subject ?? SKRect.Create(bitmap.Width, bitmap.Height), contentModels.Embed(crop).Embedding, ContentFeatures.Appearance(crop), Describe(crop).Hash));
                        }
                    }
                    string provider = detectContent ? string.Join(", ", new[] { contentModels.Providers, facesRequested ? detector?.Provider : null, faces.Count > 0 ? recognizer?.Provider : null }
                        .Where(p => !string.IsNullOrWhiteSpace(p)).SelectMany(p => p!.Split(", ", StringSplitOptions.RemoveEmptyEntries)).Distinct()) : "Image processing on CPU (models not loaded)";
                    var assessment = new PhotoAssessment(p, content, quality, provider);
                    assessments.Add(assessment); p.Quality = quality.Score;
                    p.AnalysisReason = $"{content.Kind} · {content.Explanation} {faces.Count} model-detected faces. {quality.Explanation}";
                    p.AnalysisJson = System.Text.Json.JsonSerializer.Serialize(new { version = 2, mode = options.Mode, content, quality, provider });
                    if (detectContent) { p.DuplicateGroup = exactHash; grouping.Add(Describe(bitmap) with { Photo = p, Faces = faces, Content = content, SceneEmbedding = semantic!.Embedding, Subjects = subjectFeatures }); }
                }
                catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or OnnxRuntimeException or HttpRequestException)
                { p.Quality = null; p.AnalysisJson = ""; p.AnalysisReason = "Analysis unavailable: " + e.Message; failures.Add(p.Name + ": " + e.Message); }
                finally { p.Path = originalPath; if (staging is not null) await staging.DisposeAsync(); }
                progress?.Report(new(++count, photos.Count, p.Name));
                await Task.Yield();
            }
            var groups = grouping.Finish();
            var grouped = groups.SelectMany(g => g.Photos).Select(p => p.Id).ToHashSet();
            diagnostics.AddRange(contentModels.Diagnostics);
            if (detector is not null) diagnostics.AddRange(detector.Diagnostics);
            if (recognizer is not null) diagnostics.AddRange(recognizer.Diagnostics);
            diagnostics.Add($"Candidate feature memory bounded to {options.CandidateLimit} anchors; no full-resolution photos or embeddings are persisted.");
            return new(groups, assessments, assessments.Where(a => !grouped.Contains(a.Photo.Id)).ToArray(), failures, diagnostics);
        }
        finally { detector?.Dispose(); recognizer?.Dispose(); }
    }

    public static double QualityScore(double sharpness, double exposure) => Math.Clamp(100 * (.7 * Math.Clamp(Math.Log10(1 + sharpness) / 3.5, 0, 1) + .3 * Math.Clamp(exposure, 0, 1)), 0, 100);

    public static IReadOnlyList<BestShotGroup> Group(IReadOnlyList<PhotoFeatures> features, CancellationToken ct = default, BestShotOptions? options = null)
    {
        var grouping = new CandidateGrouping(options ?? new());
        foreach (var feature in features) { ct.ThrowIfCancellationRequested(); feature.Photo.SimilarGroup = null; grouping.Add(feature); }
        return grouping.Finish();
    }

    public static bool Similar(PhotoFeatures a, PhotoFeatures b, BestShotOptions? options = null)
    {
        options ??= new();
        if (a.Photo.SourceId != b.Photo.SourceId || (!options.GroupAcrossFolders && a.Photo.Folder != b.Photo.Folder)) return false;
        var ta = a.Photo.CaptureUtc ?? a.Photo.ModifiedUtc; var tb = b.Photo.CaptureUtc ?? b.Photo.ModifiedUtc;
        if (Math.Abs((ta - tb).TotalSeconds) > options.MomentSeconds) return false;
        bool learned = a.SceneEmbedding.Length > 0 && b.SceneEmbedding.Length > 0;
        if (learned)
        {
            if (Cosine(a.SceneEmbedding, b.SceneEmbedding) < options.SceneThreshold || BitOperations.PopCount(a.Hash ^ b.Hash) > 24) return false;
            if (a.Subjects.Count == 0 || b.Subjects.Count == 0) return false;
            var subjectMatches = new HashSet<int>();
            // Instance appearance AND semantic subject similarity are required, never background or class alone.
            foreach (var subject in a.Subjects)
            {
                int match = -1; double best = options.SubjectThreshold;
                for (int i = 0; i < b.Subjects.Count; i++)
                {
                    var candidate = b.Subjects[i]; if (subjectMatches.Contains(i) || subject.Label != candidate.Label) continue;
                    double similarity = Cosine(subject.Embedding, candidate.Embedding);
                    if (similarity >= best && VectorDistance(subject.Appearance, candidate.Appearance) <= .16 && BitOperations.PopCount(subject.Hash ^ candidate.Hash) <= 16)
                    { best = similarity; match = i; }
                }
                if (match < 0) return false; subjectMatches.Add(match);
            }
            if (subjectMatches.Count != b.Subjects.Count) return false;
            if (options.Mode != AnalysisMode.ObjectAndScene && a.Content is { } ca && b.Content is { } cb &&
                ((ca.Humans is HumanPresence.FacesDetected or HumanPresence.PeopleWithoutDetectedFaces && cb.Humans == HumanPresence.NoHumanEvidence) ||
                 (cb.Humans is HumanPresence.FacesDetected or HumanPresence.PeopleWithoutDetectedFaces && ca.Humans == HumanPresence.NoHumanEvidence))) return false;
        }
        else if (VectorDistance(a.Scene, b.Scene) > .15 || BitOperations.PopCount(a.Hash ^ b.Hash) > 18) return false;
        if (options.Mode == AnalysisMode.ObjectAndScene) return true;
        // Without faces, subject/scene evidence is still sufficient; face failure is not a veto.
        if (a.Faces.Count == 0 || b.Faces.Count == 0) return learned || BitOperations.PopCount(a.Hash ^ b.Hash) <= 10;
        var fewer = a.Faces.Count <= b.Faces.Count ? a.Faces : b.Faces;
        var more = a.Faces.Count <= b.Faces.Count ? b.Faces : a.Faces;
        var used = new HashSet<int>();
        foreach (var face in fewer)
        {
            int best = -1; double score = .42;
            for (int i = 0; i < more.Count; i++)
            {
                if (used.Contains(i)) continue;
                double similarity = Cosine(face.Embedding, more[i].Embedding);
                if (similarity > score) { score = similarity; best = i; }
            }
            if (best < 0) return false;
            used.Add(best);
        }
        return true;
    }
    private static double VectorDistance(float[] a, float[] b) => a.Length == b.Length ? Math.Sqrt(a.Zip(b, (x, y) => (x - y) * (x - y)).Average()) : 1;
    public static double Cosine(float[] a, float[] b)
    {
        if (a.Length != b.Length || a.Length == 0) return 0;
        double dot = 0, aa = 0, bb = 0;
        for (int i = 0; i < a.Length; i++) { dot += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; }
        return aa == 0 || bb == 0 ? 0 : dot / Math.Sqrt(aa * bb);
    }

    public static PhotoFeatures Describe(SKBitmap bitmap)
    {
        using var small = new SKBitmap(9, 8);
        using (var canvas = new SKCanvas(small)) canvas.DrawBitmap(bitmap, SKRect.Create(9, 8));
        ulong hash = 0; var scene = new float[8 * 8 * 3]; double clipped = 0;
        for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
        {
            var c = small.GetPixel(x, y); var next = small.GetPixel(x + 1, y);
            float luma = Luma(c);
            if (luma > Luma(next)) hash |= 1UL << (y * 8 + x);
            int n = (y * 8 + x) * 3; scene[n] = c.Red / 255f; scene[n + 1] = c.Green / 255f; scene[n + 2] = c.Blue / 255f;
            if (luma < 8 || luma > 248) clipped++;
        }
        return new(new Photo(), hash, scene, [], RegionSharpness(bitmap, SKRect.Create(bitmap.Width, bitmap.Height)), 1 - clipped / 64);
    }
    private static float Luma(SKColor c) => .299f * c.Red + .587f * c.Green + .114f * c.Blue;
    private static double RegionSharpness(SKBitmap bitmap, SKRect box)
    {
        if (bitmap.Width < 3 || bitmap.Height < 3) return 0;
        int left = Math.Clamp((int)box.Left, 1, bitmap.Width - 2), right = Math.Clamp((int)box.Right, left, bitmap.Width - 2);
        int top = Math.Clamp((int)box.Top, 1, bitmap.Height - 2), bottom = Math.Clamp((int)box.Bottom, top, bitmap.Height - 2);
        double sum = 0, sq = 0; int count = 0;
        for (int y = top; y < bottom; y += 2) for (int x = left; x < right; x += 2)
        {
            double value = 4 * Luma(bitmap.GetPixel(x, y)) - Luma(bitmap.GetPixel(x - 1, y)) - Luma(bitmap.GetPixel(x + 1, y)) - Luma(bitmap.GetPixel(x, y - 1)) - Luma(bitmap.GetPixel(x, y + 1));
            sum += value; sq += value * value; count++;
        }
        return count == 0 ? 0 : Math.Max(0, sq / count - Math.Pow(sum / count, 2));
    }

    private static List<FaceFeature> Detect(AdaptiveInference detector, Func<AdaptiveInference> recognizer, SKBitmap bitmap, CancellationToken ct)
    {
        int height = 640, width = 640;
        using var input = new SKBitmap(width, height);
        float scale = Math.Min(width / (float)bitmap.Width, height / (float)bitmap.Height);
        using (var canvas = new SKCanvas(input)) { canvas.Clear(SKColors.Black); canvas.DrawBitmap(bitmap, SKRect.Create(bitmap.Width * scale, bitmap.Height * scale)); }
        var tensor = Tensor(input, false);
        var values = detector.Run(tensor).ToDictionary(v => v.Name, v => v.Values);
        var boxes = new List<(SKRect Box, SKPoint[] Points, float Score)>();
        foreach (int stride in new[] { 8, 16, 32 })
        {
            var cls = values[$"cls_{stride}"]; var obj = values[$"obj_{stride}"]; var bbox = values[$"bbox_{stride}"]; var kps = values[$"kps_{stride}"];
            int cols = width / stride;
            for (int i = 0; i < cls.Length; i++)
            {
                float score = MathF.Sqrt(Math.Clamp(cls[i], 0, 1) * Math.Clamp(obj[i], 0, 1)); if (score < .75) continue;
                int row = i / cols, col = i % cols;
                float cx = (col + bbox[i * 4]) * stride / scale, cy = (row + bbox[i * 4 + 1]) * stride / scale;
                float w = MathF.Exp(bbox[i * 4 + 2]) * stride / scale, h = MathF.Exp(bbox[i * 4 + 3]) * stride / scale;
                var points = new SKPoint[5];
                for (int p = 0; p < 5; p++) points[p] = new((col + kps[i * 10 + p * 2]) * stride / scale, (row + kps[i * 10 + p * 2 + 1]) * stride / scale);
                boxes.Add((SKRect.Create(cx - w / 2, cy - h / 2, w, h), points, score));
            }
        }
        var faces = new List<FaceFeature>();
        foreach (var face in boxes.OrderByDescending(b => b.Score).Take(500))
        {
            ct.ThrowIfCancellationRequested();
            if (faces.Count >= 32 || faces.Any(f => IntersectionOverUnion(f.Box, face.Box) > .3)) continue;
            using var crop = Align(bitmap, face.Points);
            var embedding = recognizer().Run(Tensor(crop, true));
            faces.Add(new(face.Box, face.Points, face.Score, embedding.First().Values));
        }
        return faces;
    }
    private static double IntersectionOverUnion(SKRect a, SKRect b)
    {
        float w = Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left)), h = Math.Max(0, Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top));
        return w * h / Math.Max(1, a.Width * a.Height + b.Width * b.Height - w * h);
    }
    private static DenseTensor<float> Tensor(SKBitmap bitmap, bool rgb)
    {
        var data = new DenseTensor<float>(new[] { 1, 3, bitmap.Height, bitmap.Width });
        for (int y = 0; y < bitmap.Height; y++) for (int x = 0; x < bitmap.Width; x++)
        { var c = bitmap.GetPixel(x, y); data[0, 0, y, x] = rgb ? c.Red : c.Blue; data[0, 1, y, x] = c.Green; data[0, 2, y, x] = rgb ? c.Blue : c.Red; }
        return data;
    }
    private static SKBitmap Align(SKBitmap source, SKPoint[] points)
    {
        SKPoint[] target = [new(38.2946f, 51.6963f), new(73.5318f, 51.5014f), new(56.0252f, 71.7366f), new(41.5493f, 92.3655f), new(70.7299f, 92.2041f)];
        float sx = points.Average(p => p.X), sy = points.Average(p => p.Y), tx = target.Average(p => p.X), ty = target.Average(p => p.Y);
        float dot = 0, cross = 0, norm = 0;
        for (int i = 0; i < 5; i++) { float x = points[i].X - sx, y = points[i].Y - sy, u = target[i].X - tx, v = target[i].Y - ty; dot += x * u + y * v; cross += x * v - y * u; norm += x * x + y * y; }
        float a = dot / Math.Max(.001f, norm), b = cross / Math.Max(.001f, norm);
        var output = new SKBitmap(112, 112); using var canvas = new SKCanvas(output); canvas.Clear(SKColors.Black);
        canvas.SetMatrix(new SKMatrix { ScaleX = a, SkewX = -b, TransX = tx - a * sx + b * sy, SkewY = b, ScaleY = a, TransY = ty - b * sx - a * sy, Persp2 = 1 });
        canvas.DrawBitmap(source, 0, 0); return output;
    }
}

internal sealed class CandidateGrouping(BestShotOptions options)
{
    private sealed class Anchor(PhotoFeatures feature)
    {
        public PhotoFeatures? Feature { get; set; } = feature;
        public List<Photo> Photos { get; } = [feature.Photo];
    }
    private readonly Queue<Anchor> active = new();
    private readonly List<Photo> processed = [];
    public void Add(PhotoFeatures feature)
    {
        processed.Add(feature.Photo);
        var match = active.FirstOrDefault(a => BestShotService.Similar(a.Feature!, feature, options));
        if (match is not null)
        {
            if (match.Photos.Count == 1)
            {
                match.Feature!.Photo.SimilarGroup = Guid.NewGuid().ToString("N");
            }
            feature.Photo.SimilarGroup = match.Feature!.Photo.SimilarGroup;
            match.Photos.Add(feature.Photo);
            return;
        }
        active.Enqueue(new(feature));
        if (active.Count > options.CandidateLimit)
        {
            var expired = active.Dequeue();
            // Completed groups keep only photo references; release their embedding vectors as anchors leave the window.
            expired.Feature = null;
        }
    }
    public IReadOnlyList<BestShotGroup> Finish() => ThumbnailStatus.RecommendationGroups(processed)
        .Where(g => g.Length > 1).Select(photos =>
    {
        string id = photos.Select(p => p.SimilarGroup).FirstOrDefault(id => id is not null) ?? Guid.NewGuid().ToString("N");
        foreach (var photo in photos) photo.SimilarGroup = id;
        var ranked = photos.OrderByDescending(p => p.Quality ?? double.NegativeInfinity)
            .ThenBy(p => p.Name, NaturalComparer.Instance).ThenBy(p => p.Id, StringComparer.Ordinal).ToArray();
        var preferred = ThumbnailStatus.Preferred(ranked);
        bool identical = photos.All(p => p.DuplicateGroup is not null && p.DuplicateGroup == photos[0].DuplicateGroup);
        return new BestShotGroup(id, ranked, preferred,
            (preferred.BestShotOverride ? "Manual recommendation override. " : identical ?
                "Identical original bytes: one consistent representative, with no quality advantage implied. " : "Technical quality ranking. ") +
            (identical ? "" : "Scene and subject similarity or identical original bytes required. Missing faces never count as poor quality. ") + preferred.AnalysisReason);
    }).ToArray();
}
