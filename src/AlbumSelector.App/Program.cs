using Avalonia;

namespace AlbumSelector.App;

internal static class Program
{
    public static readonly long StartupTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
    [STAThread]
    public static void Main(string[] args)
    {
        _ = StartupTimestamp;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
