namespace AlbumSelector.Core;

public enum PhotoReferenceKind { FileSystem, ContentUri, PhotoLibrary, Cloud }
public sealed record PhotoReference(PhotoReferenceKind Kind, string Identity, string DisplayName, long? Length = null);
public enum ResourcePreset { BatterySaver, LowResource, Balanced, MaximumPerformance }
public sealed record DeviceResources(bool IsCharging, int? BatteryPercent, bool IsHot, bool IsLowMemory);
public sealed record ProcessingPolicy(ResourcePreset Preset = ResourcePreset.Balanced, bool ChargingOnly = false,
    int MinimumBattery = 15, bool PauseWhenHot = true)
{
    public bool CanProcess(DeviceResources state) => (!ChargingOnly || state.IsCharging)
        && (state.IsCharging || state.BatteryPercent is null || state.BatteryPercent >= MinimumBattery)
        && (!PauseWhenHot || !state.IsHot) && !state.IsLowMemory;
    public int Workers => Preset == ResourcePreset.MaximumPerformance ? 2 : 1;
    public int CandidateLimit => Preset is ResourcePreset.BatterySaver or ResourcePreset.LowResource ? 16 : 32;
}
