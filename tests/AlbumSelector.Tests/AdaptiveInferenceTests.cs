using AlbumSelector.Core;
using AlbumSelector.Services;
using Microsoft.ML.OnnxRuntime.Tensors;
using Xunit;

namespace AlbumSelector.Tests;

public class AdaptiveInferenceTests
{
    private sealed class Factory(bool failGpu) : ILocalInferenceFactory
    {
        public string[] AvailableProviders => ["CPUExecutionProvider", "DmlExecutionProvider", "AzureExecutionProvider"];
        public List<string> Opened { get; } = [];
        public ILocalInferenceSession Open(string model, string provider)
        {
            Opened.Add(provider);
            if (provider == "DmlExecutionProvider" && failGpu) throw new InvalidOperationException("simulated GPU initialization failure");
            return new Session(provider);
        }
    }
    private sealed class Session(string provider) : ILocalInferenceSession
    {
        private int runs;
        public IReadOnlyList<InferenceOutput> Run(DenseTensor<float> input)
        {
            if (provider == "CPUExecutionProvider") Thread.Sleep(5);
            if (provider == "DmlExecutionProvider" && ++runs > 0 && FailingModel) throw new InvalidOperationException("simulated device loss");
            return [new("result", [1], [1])];
        }
        public static bool FailingModel;
        public void Dispose() { }
    }
    [Fact]
    public void CpuOnlyDoesNotProbeAcceleratorsOrRemoteProviders()
    {
        using var folder = new TestFolder(); var factory = new Factory(false); using var model = new AdaptiveInference(folder.File("model.onnx"), InferencePreference.CpuOnly, factory);
        model.Run(new DenseTensor<float>(new[] { 1 })); Assert.Equal(new[] { "CPUExecutionProvider" }, factory.Opened); Assert.Equal("CPUExecutionProvider", model.Provider);
    }
    [Fact]
    public void GpuInitialisationFailureFallsBackToCpu()
    {
        using var folder = new TestFolder(); var factory = new Factory(true); using var model = new AdaptiveInference(folder.File("model.onnx"), InferencePreference.Automatic, factory);
        model.Run(new DenseTensor<float>(new[] { 1 })); Assert.Equal("CPUExecutionProvider", model.Provider); Assert.DoesNotContain("AzureExecutionProvider", factory.Opened);
        Assert.Contains(model.Diagnostics, line => line.Contains("unavailable"));
    }
    [Fact]
    public void DeviceFailureAfterBenchmarkRecoversOnCpu()
    {
        using var folder = new TestFolder(); var factory = new Factory(false); using var model = new AdaptiveInference(folder.File("model.onnx"), InferencePreference.Automatic, factory);
        Session.FailingModel = false;
        try
        {
            var tensor = new DenseTensor<float>(new[] { 1 }); model.Run(tensor); Assert.Equal("DmlExecutionProvider", model.Provider);
            Session.FailingModel = true; model.Run(tensor); Assert.Equal("CPUExecutionProvider", model.Provider); Assert.Contains(model.Diagnostics, d => d.Contains("recovered"));
        }
        finally { Session.FailingModel = false; }
    }
}
