using AlbumSelector.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlbumSelector.App;

public sealed record PublicDriveRequest(string Link, string? ApiKey, bool RememberKey);

public sealed class PublicDriveWindow : Window
{
    public PublicDriveWindow(bool hasApiKey)
    {
        Title = "Open public Drive link"; Width = 670; Height = hasApiKey ? 390 : 590;
        MinWidth = 420; MinHeight = 320; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var link = new TextBox { Name = "PublicDriveLink", PlaceholderText = "https://drive.google.com/drive/folders/…" };
        var key = new TextBox { Name = "PublicDriveApiKey", PasswordChar = '●', PlaceholderText = "Google Drive API key", IsVisible = !hasApiKey };
        var remember = new CheckBox { Name = "RememberPublicDriveKey", Content = "Remember API key on this computer", IsVisible = !hasApiKey };
        var changeKey = new Button { Content = "Change API key", IsVisible = hasApiKey };
        changeKey.Click += (_, _) => { key.IsVisible = remember.IsVisible = true; changeKey.IsVisible = false; Height = 590; key.Focus(); };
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
                if (!hasApiKey && string.IsNullOrWhiteSpace(key.Text)) throw new InvalidOperationException("Enter an API key supplied by your app provider. Google sign-in is not required.");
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
                new TextBlock { Text = "Open public Drive link", FontSize = 25, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = "Paste a shared photograph or folder link. In Google Drive, General access must allow Anyone with the link. No Google sign-in is needed.", TextWrapping = TextWrapping.Wrap },
                link,
                new TextBlock { IsVisible = !hasApiKey, Text = "Public browsing is not configured in this build. Google requires an app API key with the Drive API enabled. Ask your app provider for a key, or enter your own below. The key is kept separate from album projects and exports.", TextWrapping = TextWrapping.Wrap },
                changeKey, key, remember, error,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { open, cancel } }
            }
            }
        };
        Opened += (_, _) => link.Focus();
    }
}
