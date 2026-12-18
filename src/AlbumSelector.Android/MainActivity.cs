using Android.App;
using Android.Content.PM;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using AlbumSelector.Mobile;
using Android.Content;
using Android.OS;
using AlbumSelector.Core;

namespace AlbumSelector.Android;

[Application]
public class AndroidApplication(nint reference, JniHandleOwnership transfer) : AvaloniaAndroidApplication<MobileApp>(reference, transfer)
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) => base.CustomizeAppBuilder(builder).WithInterFont();
}

[Activity(Label = "Album Selector", Theme = "@style/AlbumTheme", Icon = "@drawable/album_icon", MainLauncher = true,
    Exported = true, ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity
{
    private DriveAuthorization? driveAuthorization;
    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        driveAuthorization?.HandleResult(requestCode, resultCode, data);
    }
    protected override void OnResume()
    {
        base.OnResume();
        bool firstResume = driveAuthorization is null;
        driveAuthorization ??= new DriveAuthorization(this);
        MobileApp.Workspace.Drive.NativeAuthorization = driveAuthorization.AuthorizeAsync;
        if (firstResume) _ = MobileApp.Workspace.RestoreDriveSessionAsync();
        MobileWorkspace.OpenModelAsset = name => global::Android.App.Application.Context.Assets!.Open("models/" + name);
        MobileApp.Workspace.Resume();
        MobileWorkspace.ProbeDevice = () =>
        {
            using var battery = RegisterReceiver(null, new IntentFilter(Intent.ActionBatteryChanged));
            int level = battery?.GetIntExtra(BatteryManager.ExtraLevel, -1) ?? -1;
            int scale = battery?.GetIntExtra(BatteryManager.ExtraScale, 100) ?? 100;
            int plugged = battery?.GetIntExtra(BatteryManager.ExtraPlugged, 0) ?? 0;
            using var power = (PowerManager?)GetSystemService(PowerService);
            using var manager = (ActivityManager?)GetSystemService(ActivityService);
            using var memory = new ActivityManager.MemoryInfo(); manager?.GetMemoryInfo(memory);
            return new DeviceResources(plugged != 0, level < 0 ? null : level * 100 / Math.Max(1, scale),
                power?.CurrentThermalStatus >= ThermalStatus.Severe, memory.LowMemory);
        };
    }
    protected override void OnDestroy()
    {
        if (IsFinishing) AlbumSelector.Services.AppPaths.ClearCachedImages();
        base.OnDestroy();
    }
    protected override void OnPause()
    {
        MobileApp.Workspace.Suspend();
        base.OnPause();
    }
    public override void OnLowMemory()
    {
        MobileApp.Workspace.Suspend();
        base.OnLowMemory();
    }
    public override void OnTrimMemory(TrimMemory level)
    {
        if (level >= TrimMemory.RunningLow) MobileApp.Workspace.Suspend();
        base.OnTrimMemory(level);
    }
}
