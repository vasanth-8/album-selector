using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Styling;
using AlbumSelector.Services;

namespace AlbumSelector.Mobile;

public sealed class MobileApp : Application
{
    public static MobileWorkspace Workspace { get; } = new();
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Default;
        try
        {
            var theme = File.ReadAllText(Path.Combine(AppPaths.Data, "mobile-theme.txt"));
            SetTheme(theme);
        }
        catch (IOException) { }
    }
    public static void SetTheme(string theme)
    {
        if (Current is not null) Current.RequestedThemeVariant = theme switch
        { "Light" => ThemeVariant.Light, "Dark" => ThemeVariant.Dark, _ => ThemeVariant.Default };
        File.WriteAllText(Path.Combine(AppPaths.Data, "mobile-theme.txt"), theme);
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IActivityApplicationLifetime activities)
            activities.MainViewFactory = () => new MobileView { DataContext = Workspace };
        else if (ApplicationLifetime is ISingleViewApplicationLifetime single)
            single.MainView = new MobileView { DataContext = Workspace };
        base.OnFrameworkInitializationCompleted();
    }
}
