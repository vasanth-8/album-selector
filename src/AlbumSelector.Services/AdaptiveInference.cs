using AlbumSelector.Core;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace AlbumSelector.Services;

public sealed record InferenceOutput(string Name, int[] Shape, float[] Values);
public interface ILocalInferenceSession : IDisposable
{
    IReadOnlyList<InferenceOutput> Run(DenseTensor<float> input);
}
public interface ILocalInferenceFactory
{
    string[] AvailableProviders { get; }
    ILocalInferenceSession Open(string model, string provider);
}

public sealed class OnnxInferenceFactory : ILocalInferenceFactory
{
    public string[] AvailableProviders => OrtEnv.Instance().GetAvailableProviders();
    public ILocalInferenceSession Open(string model, string provider)
    {
        using var options = new SessionOptions
        {
            IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 3, 1, 4),
            InterOpNumThreads = 1,
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            EnableMemoryPattern = provider != "DmlExecutionProvider",
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL
        };
        switch (provider)
        {
            case "CPUExecutionProvider": break;
            case "DmlExecutionProvider": options.AppendExecutionProvider_DML(0); break;
            case "CUDAExecutionProvider": options.AppendExecutionProvider_CUDA(0); break;
            case "CoreMLExecutionProvider": options.AppendExecutionProvider_CoreML(); break;
            default: throw new NotSupportedException("This local inference provider has no validated adapter: " + provider);
        }
        return new OnnxSession(new InferenceSession(model, options));
    }
    private sealed class OnnxSession(InferenceSession session) : ILocalInferenceSession
    {
        public IReadOnlyList<InferenceOutput> Run(DenseTensor<float> input)
        {
            using var results = session.Run([NamedOnnxValue.CreateFromTensor(session.InputMetadata.Keys.First(), input)]);
            return results.Select(result => { var tensor = result.AsTensor<float>(); return new InferenceOutput(result.Name, tensor.Dimensions.ToArray(), tensor.ToArray()); }).ToArray();
        }
        public void Dispose() => session.Dispose();
    }
}

// Owns at most one native session. Benchmark trials are disposed before opening the next provider.
public sealed class AdaptiveInference(string model, InferencePreference preference, ILocalInferenceFactory? factory = null) : IDisposable
{
    private static readonly ConcurrentDictionary<string, string> Choices = new();
    private readonly ILocalInferenceFactory factory = factory ?? new OnnxInferenceFactory();
    private ILocalInferenceSession? session;
    public string Provider { get; private set; } = "Not loaded";
    public List<string> Diagnostics { get; } = [];
    private string CacheKey => $"{model}:{new FileInfo(model).LastWriteTimeUtc.Ticks}:{Environment.ProcessorCount}:{string.Join(',', factory.AvailableProviders)}";

    public IReadOnlyList<InferenceOutput> Run(DenseTensor<float> input)
    {
        if (session is null) Initialise(input);
        try { return session!.Run(input); }
        catch (Exception e) when (Provider != "CPUExecutionProvider" && Recoverable(e))
        {
            Diagnostics.Add($"{Provider} failed; recovered on CPU ({e.GetType().Name}).");
            session?.Dispose(); session = null; Provider = "CPUExecutionProvider";
            Choices[CacheKey] = Provider; session = factory.Open(model, Provider); return session.Run(input);
        }
    }
    private void Initialise(DenseTensor<float> input)
    {
        string selected = "CPUExecutionProvider";
        if (preference == InferencePreference.Automatic && !Choices.TryGetValue(CacheKey, out selected!))
        {
            selected = "CPUExecutionProvider"; double bestTime = double.PositiveInfinity;
            IReadOnlyList<InferenceOutput>? reference = null;
            // Azure is deliberately excluded: this pipeline never sends photographs to a remote provider.
            var candidates = new[] { "CPUExecutionProvider", "DmlExecutionProvider", "CUDAExecutionProvider", "CoreMLExecutionProvider" }.Intersect(factory.AvailableProviders);
            foreach (var provider in candidates)
            {
                try
                {
                    using var trial = factory.Open(model, provider);
                    var warmup = trial.Run(input);
                    var watch = Stopwatch.StartNew(); var validation = trial.Run(input); watch.Stop();
                    if (!Valid(validation) || !Compatible(warmup, validation)) throw new InvalidOperationException("Provider output validation failed.");
                    if (provider == "CPUExecutionProvider") reference = validation;
                    else if (reference is null || !MatchesReference(reference, validation)) throw new InvalidOperationException("Provider disagrees with CPU reference.");
                    double elapsed = watch.Elapsed.TotalMilliseconds;
                    Diagnostics.Add($"{Path.GetFileName(model)} · {provider}: representative model test {elapsed:0.00} ms.");
                    if (elapsed < bestTime * .9) { selected = provider; bestTime = elapsed; }
                }
                catch (Exception e) when (Recoverable(e)) { Diagnostics.Add($"{provider} unavailable for this model ({e.GetType().Name})."); }
            }
            Choices[CacheKey] = selected;
        }
        // CPU-only mode never reuses a cached accelerator selection.
        if (preference == InferencePreference.CpuOnly) selected = "CPUExecutionProvider";
        try { session = factory.Open(model, selected); Provider = selected; }
        catch (Exception e) when (selected != "CPUExecutionProvider" && Recoverable(e))
        {
            Diagnostics.Add($"{selected} could not reopen; using CPU ({e.GetType().Name}).");
            Provider = "CPUExecutionProvider"; Choices[CacheKey] = Provider; session = factory.Open(model, Provider);
        }
    }
    private static bool Valid(IReadOnlyList<InferenceOutput> values) => values.Count > 0 && values.All(v => v.Values.Length > 0 && v.Values.All(float.IsFinite));
    private static bool Compatible(IReadOnlyList<InferenceOutput> a, IReadOnlyList<InferenceOutput> b) => a.Count == b.Count && a.Zip(b).All(p => p.First.Shape.SequenceEqual(p.Second.Shape));
    private static bool MatchesReference(IReadOnlyList<InferenceOutput> reference, IReadOnlyList<InferenceOutput> result)
    {
        if (!Compatible(reference, result)) return false;
        foreach (var pair in reference.Zip(result))
        {
            int samples = 0, disagreements = 0, step = Math.Max(1, pair.First.Values.Length / 512);
            for (int i = 0; i < pair.First.Values.Length; i += step)
            {
                samples++; double expected = pair.First.Values[i];
                if (Math.Abs(pair.Second.Values[i] - expected) > .05 + .05 * Math.Abs(expected)) disagreements++;
            }
            if (disagreements > samples * .02) return false;
        }
        return true;
    }
    private static bool Recoverable(Exception e) => e is OnnxRuntimeException or NotSupportedException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException or OutOfMemoryException;
    public void Dispose() { session?.Dispose(); session = null; }
}
