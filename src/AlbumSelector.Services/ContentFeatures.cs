using AlbumSelector.Core;
using SkiaSharp;

namespace AlbumSelector.Services;

public sealed record SubjectFeature(string Label, SKRect Box, float[] Embedding, float[] Appearance, ulong Hash);

public static class ContentFeatures
{
    public static ContentAssessment Classify(IReadOnlyList<DetectedSubject> objects, int faces, SemanticPrediction? semantic, bool assessed = true)
    {
        if (!assessed) return new(ContentKind.Unknown, HumanPresence.Unknown, 0, 0, [], "Content detection was not requested in general quality mode.");
        int people = Math.Max(faces, objects.Count(o => o.ClassId == 0 && o.Confidence >= .55));
        bool weakPersonEvidence = objects.Any(o => o.ClassId == 0 && o.Confidence < .55);
        var nonHuman = objects.Where(o => o.ClassId != 0 && o.ClassId is not (24 or 27) && o.Confidence >= .5).ToArray();
        ContentKind kind = people > 0 ? nonHuman.Length > 0 ? ContentKind.Mixed : people switch { 1 => ContentKind.Portrait, 2 => ContentKind.Couple, _ => ContentKind.Group }
            : objects.Any(o => o.ClassId is >= 14 and <= 23) ? ContentKind.Animals
            : objects.Any(o => o.ClassId is >= 46 and <= 55) ? ContentKind.Food
            : objects.Any(o => o.ClassId is 58 or 75) ? ContentKind.Decorations
            : SemanticKind(semantic?.Label ?? "", semantic?.ClassId ?? -1);
        if (kind == ContentKind.Unknown && nonHuman.Length > 0) kind = ContentKind.Objects;
        bool nonHumanEvidence = nonHuman.Any(o => o.Confidence >= .45) || (semantic?.Confidence >= .35 && kind != ContentKind.Unknown);
        HumanPresence humans = faces > 0 ? HumanPresence.FacesDetected : people > 0 ? HumanPresence.PeopleWithoutDetectedFaces
            : nonHumanEvidence && !weakPersonEvidence ? HumanPresence.NoHumanEvidence : HumanPresence.Unknown;
        string explanation = humans switch
        {
            HumanPresence.FacesDetected => $"{faces} model-detected faces; {people} person/face detections in total.",
            HumanPresence.PeopleWithoutDetectedFaces => $"{people} person detections, but no face detected. This is not classified as a no-human photograph.",
            HumanPresence.NoHumanEvidence => "Non-human subject evidence with no person or face detection; small/occluded humans can still be missed.",
            _ => "Content is uncertain. No detected face alone does not establish that the image contains no humans."
        };
        var labels = objects.Select(o => o.Label).Concat(semantic is null ? [] : new[] { semantic.Label.Split(',')[0] }).Distinct().Take(12).ToArray();
        return new(kind, humans, people, faces, labels, explanation);
    }
    public static ContentKind SemanticKind(string label, int id)
    {
        label = label.ToLowerInvariant();
        if (id is >= 0 and <= 397) return ContentKind.Animals;
        if (Contains(label, "necklace", "jewel", "earring", "bracelet", "brooch", "ringlet", "diamond")) return ContentKind.Jewellery;
        if (Contains(label, "daisy", "flower", "orchid", "lady's slipper", "rose", "sunflower", "tulip")) return ContentKind.Flowers;
        if (id is >= 924 and <= 969 || Contains(label, "food", "pizza", "cake", "coffee", "bread", "plate", "soup")) return ContentKind.Food;
        if (Contains(label, "palace", "church", "monastery", "building", "tower", "bridge", "mosque", "castle", "dome", "library", "architecture")) return ContentKind.Architecture;
        if (Contains(label, "mountain", "valley", "seashore", "lakeside", "volcano", "cliff", "promontory", "coral reef", "sandbar", "forest", "alp")) return ContentKind.Landscape;
        if (Contains(label, "vase", "candle", "altar", "decoration", "balloon", "chandelier", "garland")) return ContentKind.Decorations;
        return id >= 0 ? ContentKind.Objects : ContentKind.Unknown;
    }
    private static bool Contains(string value, params string[] keywords) => keywords.Any(value.Contains);

    public static SKRect? SalientRegion(SKBitmap bitmap)
    {
        using var sample = QualityAnalyzer.Resize(bitmap, 96); int w = sample.Width, h = sample.Height;
        double r = 0, g = 0, b = 0; int border = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            if (x < 3 || y < 3 || x >= w - 3 || y >= h - 3) { var c = sample.GetPixel(x, y); r += c.Red; g += c.Green; b += c.Blue; border++; }
        r /= border; g /= border; b /= border;
        int left = w, top = h, right = 0, bottom = 0, count = 0;
        for (int y = 2; y < h - 2; y++) for (int x = 2; x < w - 2; x++)
        {
            var c = sample.GetPixel(x, y);
            if (Math.Sqrt(Math.Pow(c.Red - r, 2) + Math.Pow(c.Green - g, 2) + Math.Pow(c.Blue - b, 2)) < 45) continue;
            left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x); bottom = Math.Max(bottom, y); count++;
        }
        if (count < w * h * .025 || count > w * h * .85 || right <= left || bottom <= top) return null;
        float sx = bitmap.Width / (float)w, sy = bitmap.Height / (float)h;
        return new(Math.Max(0, (left - 2) * sx), Math.Max(0, (top - 2) * sy), Math.Min(bitmap.Width, (right + 3) * sx), Math.Min(bitmap.Height, (bottom + 3) * sy));
    }
    public static SKBitmap Crop(SKBitmap source, SKRect region)
    {
        int left = Math.Clamp((int)region.Left, 0, source.Width - 1), top = Math.Clamp((int)region.Top, 0, source.Height - 1);
        int right = Math.Clamp((int)Math.Ceiling(region.Right), left + 1, source.Width), bottom = Math.Clamp((int)Math.Ceiling(region.Bottom), top + 1, source.Height);
        var crop = new SKBitmap(Math.Min(320, right - left), Math.Min(320, bottom - top));
        using var canvas = new SKCanvas(crop); canvas.DrawBitmap(source, new SKRect(left, top, right, bottom), SKRect.Create(crop.Width, crop.Height)); return crop;
    }
    public static float[] Appearance(SKBitmap image)
    {
        // Include foreground colour and spatial gradients; a semantic class or matching background alone is insufficient.
        using var sample = new SKBitmap(16, 16); using (var canvas = new SKCanvas(sample)) canvas.DrawBitmap(image, SKRect.Create(16, 16));
        var values = new float[16 * 16 * 4];
        for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
        {
            var c = sample.GetPixel(x, y); int i = (y * 16 + x) * 4;
            values[i] = c.Red / 255f; values[i + 1] = c.Green / 255f; values[i + 2] = c.Blue / 255f;
            values[i + 3] = Math.Abs(QualityAnalyzer.Luma(c) - QualityAnalyzer.Luma(sample.GetPixel(Math.Min(15, x + 1), y))) / 255f;
        }
        return values;
    }
}
