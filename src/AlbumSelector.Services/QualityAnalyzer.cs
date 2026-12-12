using AlbumSelector.Core;
using SkiaSharp;

namespace AlbumSelector.Services;

public static class QualityAnalyzer
{
    public static QualityAssessment Assess(SKBitmap bitmap, int originalWidth, int originalHeight, SKRect? subject,
        IReadOnlyList<FaceFeature> faces, BestShotOptions options)
    {
        using var sample = Resize(bitmap, 320);
        int w = sample.Width, h = sample.Height;
        var luminance = new float[w * h]; var histogram = new int[256];
        double clipped = 0, neutralRed = 0, neutralGreen = 0, neutralBlue = 0; int neutrals = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            var c = sample.GetPixel(x, y); float luma = Luma(c); luminance[y * w + x] = luma; histogram[Math.Clamp((int)luma, 0, 255)]++;
            if (luma < 5 || luma > 250) clipped++;
            // Colour balance is meaningful only where the image contains approximately neutral, midtone pixels.
            int spread = Math.Max(c.Red, Math.Max(c.Green, c.Blue)) - Math.Min(c.Red, Math.Min(c.Green, c.Blue));
            if (luma is > 35 and < 220 && spread < 35) { neutrals++; neutralRed += c.Red; neutralGreen += c.Green; neutralBlue += c.Blue; }
        }
        double sharp = Sharpness(luminance, w, h, SKRect.Create(w, h));
        float sx = w / (float)bitmap.Width, sy = h / (float)bitmap.Height;
        SKRect? region = subject is { } r ? new SKRect(r.Left * sx, r.Top * sy, r.Right * sx, r.Bottom * sy) : null;
        var metrics = new List<MetricValue>
        {
            new(QualityMetric.Sharpness, DetailScore(sharp), "Laplacian detail on a bounded display-sized sample; artistic blur may be intentional."),
            new(QualityMetric.SubjectClarity, region is { } box ? DetailScore(Sharpness(luminance, w, h, box)) : null,
                region is null ? "No reliable subject region was found." : "Detail measured inside the detected/salient subject, independently of background blur."),
            new(QualityMetric.Exposure, 1 - clipped / luminance.Length, "Fraction of luminance samples outside near-black/white clipping."),
            new(QualityMetric.Resolution, originalWidth > 0 && originalHeight > 0 ? Math.Clamp(Math.Sqrt((double)originalWidth * originalHeight / 12_000_000), 0, 1) : null, "Original image pixel dimensions, not thumbnail dimensions."),
            new(QualityMetric.Contrast, Math.Clamp((Percentile(histogram, .95) - Percentile(histogram, .05)) / 120d, 0, 1), "Robust tonal separation; low-key and soft images may be intentionally low contrast."),
            new(QualityMetric.ColourBalance, neutrals >= luminance.Length * .05 ? 1 - Math.Clamp((Math.Max(neutralRed, Math.Max(neutralGreen, neutralBlue)) - Math.Min(neutralRed, Math.Min(neutralGreen, neutralBlue))) / neutrals / 35, 0, 1) : null,
                "Neutral-pixel colour-cast proxy; unavailable for strongly coloured scenes rather than penalising food, flowers or sunsets."),
            new(QualityMetric.Composition, region is { } composition ? Composition(composition, w, h) : null,
                "Subject placement/framing proxy: centre or rule-of-thirds placement. Unavailable without a subject region."),
            new(QualityMetric.EyeOpenness, null, "No validated eye-openness model is installed; this metric never reduces the score.")
        };
        double faceDetail = faces.Count == 0 ? 0 : faces.Average(f => DetailScore(Sharpness(luminance, w, h, new(f.Box.Left * sx, f.Box.Top * sy, f.Box.Right * sx, f.Box.Bottom * sy))));
        bool useFaces = options.Mode is AnalysisMode.Automatic or AnalysisMode.HumanFocused && faces.Count > 0;
        metrics.Add(new(QualityMetric.FaceSharpness, useFaces ? faceDetail : null,
            useFaces ? "Average detail over every detected face; missing faces are not assigned zero." : "Face sharpness unavailable/not requested; absence of faces is not a quality defect."));
        var residuals = new List<double>(); double gx2 = 0, gy2 = 0, gxy = 0; int gradients = 0;
        for (int y = 1; y + 1 < h; y++) for (int x = 1; x + 1 < w; x++)
        {
            int i = y * w + x; double gx = luminance[i + 1] - luminance[i - 1], gy = luminance[i + w] - luminance[i - w];
            double energy = gx * gx + gy * gy;
            if (energy > 100) { gx2 += gx * gx; gy2 += gy * gy; gxy += gx * gy; gradients++; }
            if (energy < 100)
            {
                double average = (luminance[i - 1] + luminance[i + 1] + luminance[i - w] + luminance[i + w]) / 4;
                residuals.Add(Math.Abs(luminance[i] - average));
            }
        }
        residuals.Sort();
        metrics.Add(new(QualityMetric.Noise, residuals.Count >= 64 ? 1 - Math.Clamp(residuals[residuals.Count / 2] * 1.4826 / 18, 0, 1) : null,
            "Robust smooth-region residual proxy; texture/edge regions are excluded. Not a calibrated sensor-noise estimate."));
        double coherence = Math.Sqrt(Math.Pow(gx2 - gy2, 2) + 4 * gxy * gxy) / Math.Max(1, gx2 + gy2);
        // A dominant edge direction alone is not proof of motion (e.g. architecture). Require both low detail and directional evidence.
        double? motion = gradients >= 100 && coherence > .85 && sharp < 200 ? 1 - coherence * (1 - DetailScore(sharp)) : null;
        metrics.Add(new(QualityMetric.MotionBlur, motion, "Directional blur proxy only when low detail and coherent gradients agree; otherwise unavailable. Architecture/lines alone do not imply camera motion."));
        return QualityScoring.Calculate(metrics, options.Weights);
    }

    internal static float Luma(SKColor c) => .299f * c.Red + .587f * c.Green + .114f * c.Blue;
    internal static double DetailScore(double variance) => Math.Clamp(Math.Log10(1 + Math.Max(0, variance)) / 3.5, 0, 1);
    internal static SKBitmap Resize(SKBitmap bitmap, int edge)
    {
        float ratio = Math.Min(1, edge / (float)Math.Max(bitmap.Width, bitmap.Height));
        var result = new SKBitmap(Math.Max(1, (int)(bitmap.Width * ratio)), Math.Max(1, (int)(bitmap.Height * ratio)));
        using var canvas = new SKCanvas(result); canvas.DrawBitmap(bitmap, SKRect.Create(result.Width, result.Height)); return result;
    }
    private static int Percentile(int[] histogram, double percentile)
    {
        double target = histogram.Sum() * percentile; int seen = 0;
        for (int i = 0; i < histogram.Length; i++) { seen += histogram[i]; if (seen >= target) return i; }
        return 255;
    }
    private static double Composition(SKRect box, int width, int height)
    {
        double x = box.MidX / width, y = box.MidY / height;
        double distance = new[] { (.5, .5), (1d / 3, 1d / 3), (2d / 3, 1d / 3), (1d / 3, 2d / 3), (2d / 3, 2d / 3) }
            .Min(p => Math.Sqrt(Math.Pow(x - p.Item1, 2) + Math.Pow(y - p.Item2, 2)));
        return Math.Clamp(1 - distance, 0, 1);
    }
    internal static double Sharpness(float[] luma, int width, int height, SKRect box)
    {
        if (width < 3 || height < 3) return 0;
        int left = Math.Clamp((int)box.Left, 1, width - 2), right = Math.Clamp((int)box.Right, left, width - 2);
        int top = Math.Clamp((int)box.Top, 1, height - 2), bottom = Math.Clamp((int)box.Bottom, top, height - 2);
        double sum = 0, square = 0; int count = 0;
        for (int y = top; y < bottom; y++) for (int x = left; x < right; x++)
        {
            int i = y * width + x; double value = 4 * luma[i] - luma[i - 1] - luma[i + 1] - luma[i - width] - luma[i + width];
            sum += value; square += value * value; count++;
        }
        return count == 0 ? 0 : Math.Max(0, square / count - Math.Pow(sum / count, 2));
    }
}
