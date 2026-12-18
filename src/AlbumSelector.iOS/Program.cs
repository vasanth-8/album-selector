using Foundation;
using UIKit;
using Avalonia;
using Avalonia.iOS;
using AlbumSelector.Mobile;

namespace AlbumSelector.iOS;

[Register("AppDelegate")]
public class AppDelegate : AvaloniaAppDelegate<MobileApp>
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) => base.CustomizeAppBuilder(builder).WithInterFont();
    [Export("applicationWillTerminate:")]
    public virtual void WillTerminate(UIApplication application) => AlbumSelector.Services.AppPaths.ClearTemporaryCache();
    [Export("applicationDidEnterBackground:")]
    public virtual void DidEnterBackground(UIApplication application) => MobileApp.Workspace.Suspend();
}
internal static class Program
{
    private static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}
