using Microsoft.ML.OnnxRuntime;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

namespace AlbumSelector.Services;

public sealed record HardwareInfo(string OS, string Architecture, int LogicalProcessors, long AvailableMemoryBytes, string Instructions, string[] Providers);

public static class HardwareService
{
    public static HardwareInfo Detect() => new(RuntimeInformation.OSDescription, RuntimeInformation.ProcessArchitecture.ToString(),
        Environment.ProcessorCount, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
        $"SSE2={Sse2.IsSupported}; AVX2={Avx2.IsSupported}; ARM SIMD={AdvSimd.IsSupported}", OrtEnv.Instance().GetAvailableProviders());

    public static string Diagnostics()
    {
        var h = Detect();
        return $"{h.OS}\nArchitecture: {h.Architecture}\nLogical processors: {h.LogicalProcessors}\nRuntime memory budget: {h.AvailableMemoryBytes / 1073741824d:0.0} GB\n{h.Instructions}\nAvailable ONNX providers: {string.Join(", ", h.Providers)}\nBest Shot inference: lazy per-model local-provider test/benchmark, or CPU-only setting.\nDML builds permit DML/CPU partitioning; no per-operator GPU/NPU claim.\nActive configuration is recorded in each analysis result. Availability does not imply model compatibility.\nApp data: {AppPaths.Data}\nCache: {AppPaths.Cache}";
    }
}

public interface IInferenceBackend : IDisposable
{
    string Provider { get; }
    InferenceSession Open(string model);
}

public sealed class CpuInferenceBackend : IInferenceBackend
{
    public string Provider => "CPUExecutionProvider";
    public InferenceSession Open(string model)
    {
        using var options = new SessionOptions { IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 3, 1, 4), InterOpNumThreads = 1, GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL, LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR };
        return new InferenceSession(model, options);
    }
    public void Dispose() { }
}
