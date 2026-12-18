using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlbumSelector.App;

public sealed record PublicDriveRequest(string Link, string? ApiKey, bool RememberKey);

public sealed class PublicDriveWindow : AlbumSelector.ExportUI.ScreenAwareWindow
{
    public PublicDriveWindow(bool hasApiKey)
    {
        Title = "Open Drive link"; Width = 670; Height = 450;
        MinWidth = 420; MinHeight = 320; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var link = new TextBox { Name = "PublicDriveLink", PlaceholderText = "https://drive.google.com/drive/folders/…" };
        var key = new TextBox { Name = "PublicDriveApiKey", PasswordChar = '●', PlaceholderText = hasApiKey ? "Leave blank to use the configured API key" : "Optional Google Drive API key" };
        var remember = new CheckBox { Name = "RememberPublicDriveKey", Content = "Remember API key on this computer" };
        var settings = new Expander
        {
            Name = "DriveConnectionSettings",
            Header = "Connection settings",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new StackPanel
            {
                Spacing = 12,
                Children = {
                new TextBlock { Text = "An optional app API key enables public browsing without sign-in. Without one, the app uses Google sign-in. Your OAuth configuration is managed separately.", TextWrapping = TextWrapping.Wrap }, key, remember }
            }
        };
        settings.PropertyChanged += (_, e) => { if (e.Property == Expander.IsExpandedProperty) Height = settings.IsExpanded ? 650 : 450; };
        var error = new TextBlock { Name = "PublicDriveError", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.OrangeRed };
        var open = new Button { Name = "OpenPublicDrive", Content = "Open link", Classes = { "accent" }, IsDefault = true };
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        open.Click += (_, _) =>
        {
            try
            {
                string input = link.Text?.Trim() ?? "";
                GoogleDriveService.ParseLink(input);
                GoogleDriveService.ValidatePublicApiKey(key.Text);
                Close(new PublicDriveRequest(input, key.Text?.Trim(), remember.IsChecked == true));
            }
            catch (Exception e) when (e is FormatException or InvalidOperationException) { error.Text = e.Message; }
        };
        Content = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = new StackPanel
            {
                Margin = new Thickness(24),
                Spacing = 16,
                Children =
            {
                new TextBlock { Text = "Open Drive link", FontSize = 25, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = "Paste a Google Drive photograph or folder link. We'll try to open it directly. If sign-in is needed, continue in your browser and return here.", TextWrapping = TextWrapping.Wrap },
                link,
                settings, error,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { open, cancel } }
            }
            }
        };
        Opened += (_, _) => link.Focus();
    }
}
