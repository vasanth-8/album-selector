using AlbumSelector.Core;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;
using System.Security.Cryptography;

namespace AlbumSelector.Services;

public sealed record DetectedSubject(int ClassId, string Label, SKRect Box, float Confidence);
public sealed record SemanticPrediction(float[] Embedding, int ClassId, string Label, double Confidence);

public sealed class ContentModels(string directory, BestShotOptions options) : IDisposable
{
    public const string SemanticModel = "mobilenetv2-12.onnx";
    public const string ObjectModel = "object_detection_nanodet_2022nov.onnx";
    private AdaptiveInference? semantic, objects;
    private string[]? labels;
    public string Providers => string.Join(", ", new[] { semantic?.Provider, objects?.Provider }.Where(p => p is not null).Distinct());
    public IEnumerable<string> Diagnostics => (semantic?.Diagnostics ?? []).Concat(objects?.Diagnostics ?? []);
    public static void Verify(string path, string checksum)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Analysis model/data missing: " + Path.GetFileName(path) + ". Run download_models.bat and rebuild.");
        using var stream = File.OpenRead(path);
        if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(checksum, StringComparison.OrdinalIgnoreCase)) throw new IOException("Analysis model/data checksum mismatch: " + Path.GetFileName(path));
    }
    public SemanticPrediction Embed(SKBitmap image)
    {
        if (semantic is null)
        {
            Verify(Path.Combine(directory, SemanticModel), "c0c3f76d93fa3fd6580652a45618618a220fced18babf65774ed169de0432ad5");
            Verify(Path.Combine(directory, "imagenet-labels.txt"), "acf75ef0abe89694b19056e0796401068b459c457baa30335f240c7692857355");
            labels = File.ReadAllLines(Path.Combine(directory, "imagenet-labels.txt")).Select(s => s[(s.IndexOf(' ') + 1)..]).ToArray();
            semantic = new(Path.Combine(directory, SemanticModel), options.Hardware);
        }
        using var scaled = new SKBitmap(224, 224);
        using (var canvas = new SKCanvas(scaled)) canvas.DrawBitmap(image, SKRect.Create(224, 224));
        var tensor = new DenseTensor<float>(new[] { 1, 3, 224, 224 });
        float[] mean = [.485f, .456f, .406f], std = [.229f, .224f, .225f];
        for (int y = 0; y < 224; y++) for (int x = 0; x < 224; x++)
        {
            var c = scaled.GetPixel(x, y);
            tensor[0, 0, y, x] = (c.Red / 255f - mean[0]) / std[0];
            tensor[0, 1, y, x] = (c.Green / 255f - mean[1]) / std[1]; tensor[0, 2, y, x] = (c.Blue / 255f - mean[2]) / std[2];
        }
        var logits = semantic.Run(tensor).First().Values;
        int best = Array.IndexOf(logits, logits.Max());
        double confidence = 1 / logits.Sum(v => Math.Exp(Math.Clamp(v - logits[best], -80, 0)));
        // Centred, L2-normalised classifier logits are a compact semantic representation, not a calibrated retrieval model.
        float average = logits.Average(); var embedding = logits.Select(v => v - average).ToArray();
        double norm = Math.Sqrt(embedding.Sum(v => (double)v * v));
        if (norm > 0) for (int i = 0; i < embedding.Length; i++) embedding[i] /= (float)norm;
        return new(embedding, best, labels![best], confidence);
    }
    public IReadOnlyList<DetectedSubject> Detect(SKBitmap image)
    {
        if (objects is null)
        {
            Verify(Path.Combine(directory, ObjectModel), "4b82da9944b88577175ee23a459dce2e26e6e4be573def65b1055dc2d9720186");
            objects = new(Path.Combine(directory, ObjectModel), options.Hardware);
        }
        const int edge = 416; using var scaled = new SKBitmap(edge, edge);
        float scale = Math.Min(edge / (float)image.Width, edge / (float)image.Height);
        using (var canvas = new SKCanvas(scaled)) { canvas.Clear(SKColors.Black); canvas.DrawBitmap(image, SKRect.Create(image.Width * scale, image.Height * scale)); }
        var input = new DenseTensor<float>(new[] { 1, 3, edge, edge });
        for (int y = 0; y < edge; y++) for (int x = 0; x < edge; x++)
        {
            var c = scaled.GetPixel(x, y); input[0, 0, y, x] = (c.Blue - 103.53f) / 57.375f;
            input[0, 1, y, x] = (c.Green - 116.28f) / 57.12f; input[0, 2, y, x] = (c.Red - 123.675f) / 58.395f;
        }
        var output = objects.Run(input); var boxes = new List<DetectedSubject>();
        foreach (int stride in new[] { 8, 16, 32 })
        {
            int side = edge / stride, count = side * side;
            var scores = output.First(o => o.Values.Length == count * 80).Values;
            var distances = output.First(o => o.Values.Length == count * 32).Values;
            for (int i = 0; i < count; i++)
            {
                int label = 0; float score = scores[i * 80];
                for (int c = 1; c < 80; c++) if (scores[i * 80 + c] > score) { score = scores[i * 80 + c]; label = c; }
                if (score < .35f) continue;
                float Distance(int direction)
                {
                    int offset = i * 32 + direction * 8; float max = distances.AsSpan(offset, 8).ToArray().Max(); double sum = 0, weighted = 0;
                    for (int n = 0; n < 8; n++) { double value = Math.Exp(distances[offset + n] - max); sum += value; weighted += value * n; }
                    return (float)(weighted / sum * stride);
                }
                float cx = i % side * stride + .5f * (stride - 1), cy = i / side * stride + .5f * (stride - 1);
                var rect = new SKRect(Math.Clamp((cx - Distance(0)) / scale, 0, image.Width), Math.Clamp((cy - Distance(1)) / scale, 0, image.Height),
                    Math.Clamp((cx + Distance(2)) / scale, 0, image.Width), Math.Clamp((cy + Distance(3)) / scale, 0, image.Height));
                if (rect.Width >= 8 && rect.Height >= 8) boxes.Add(new(label, CocoLabels[label], rect, score));
            }
        }
        var kept = new List<DetectedSubject>();
        foreach (var candidate in boxes.OrderByDescending(b => b.Confidence).Take(1000))
        {
            if (!kept.Any(k => k.ClassId == candidate.ClassId && IoU(k.Box, candidate.Box) > .5)) kept.Add(candidate);
            if (kept.Count >= 48) break;
        }
        return kept;
    }
    public static double IoU(SKRect a, SKRect b)
    {
        float area = Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left)) * Math.Max(0, Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top));
        return area / Math.Max(1, a.Width * a.Height + b.Width * b.Height - area);
    }
    public static readonly string[] CocoLabels = "person,bicycle,car,motorcycle,airplane,bus,train,truck,boat,traffic light,fire hydrant,stop sign,parking meter,bench,bird,cat,dog,horse,sheep,cow,elephant,bear,zebra,giraffe,backpack,umbrella,handbag,tie,suitcase,frisbee,skis,snowboard,sports ball,kite,baseball bat,baseball glove,skateboard,surfboard,tennis racket,bottle,wine glass,cup,fork,knife,spoon,bowl,banana,apple,sandwich,orange,broccoli,carrot,hot dog,pizza,donut,cake,chair,couch,potted plant,bed,dining table,toilet,tv,laptop,mouse,remote,keyboard,cell phone,microwave,oven,toaster,sink,refrigerator,book,clock,vase,scissors,teddy bear,hair drier,toothbrush".Split(',');
    public void Dispose() { semantic?.Dispose(); objects?.Dispose(); }
}
