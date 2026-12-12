using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlbumSelector.App;

public sealed class HelpWindow : Window
{
    public const string DriveHelp = "For publicly shared photographs or folders, choose Open public Drive link in the sidebar and paste the link. General access must allow Anyone with the link. Public browsing uses an app API key and does not require Google sign-in. If no key is configured, the dialog explains the requirement and lets you enter one, with an option to remember it on this computer.\n\nFor private folders: Google Drive sign-in must be enabled by the provider of your copy of Album Selector. If you see that Google Drive is unavailable, ask whoever supplied or manages the app for a Google Drive-enabled build. This is not a problem with your Google account.\n\nYou do not need to find a documentation file or create developer credentials. Local folders continue to work without Google sign-in or internet access. If your photographs are already on this computer, use Add folder.\n\nWhen Google Drive is available, Album Selector opens your system browser for Google sign-in. Return to the app after signing in. You can disconnect in Settings. Never share your Google password with the app provider.";
    public HelpWindow(bool googleDrive = false)
    {
        Title = "Album Selector · Help"; Width = 760; Height = 620; MinWidth = 520; MinHeight = 380; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var tabs = new TabControl { Name = "HelpTopics" };
        void Topic(string title, string body) => tabs.Items.Add(new TabItem
        {
            Header = title,
            Content = new ScrollViewer
            {
                Margin = new Thickness(16),
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                Content = new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap, LineHeight = 24 }
            }
        });
        Topic("Getting started", "1. Create or open a project.\n2. Choose Add folder to import photographs from this computer. Source originals stay where they are.\n3. Use Keep or Selected for the album to choose photographs. Ratings, categories and tags help organise your selection.\n4. Open Export selection to copy originals or export filenames.\n\nDouble-click a photograph for the large preview. Use Previous/Next, Left/Right or the bottom filmstrip to navigate. Keep this photograph and Space update the same album selection as the gallery. Home/End jump to the first/last photo; Fit resets zoom and F11 toggles full screen.\n\nPhoto selection goal in Settings is a reference count, such as 100. You can select more or fewer photos. It does not select photographs automatically.\n\nReview changes autosave to the project. A filtered gallery does not remove hidden photographs from your selection. The left sidebar scrolls when there are more options than the window can show. Help and Settings stay at the bottom of the sidebar.");
        Topic("Google Drive", DriveHelp);
        Topic("Exports", "Filename lists and original-photo copies have independent category settings. CSV, TXT, JSON, XLSX and PDF lists are available, along with PDF contact sheets.\n\nBefore copying originals, Album Selector scans for destination conflicts. The default is one batch review with safe keep-both names. Review every proposed path, apply a policy to all conflicts or override individual photographs. Existing destination files are overwritten only with explicit consent.\n\nThe export manifest records original, planned and actual filenames, successful copies, renames, skips and failures. Source photographs are never opened for writing.");
        Topic("Shortcuts", "Space: toggle selection\nArrow keys: previous / next photograph\nEnter: large preview\nF: favourite · X: reject · P: select\n0–5: rating\nCtrl/Cmd+A: select visible\nCtrl/Cmd+Z / Y: undo / redo\nCtrl/Cmd+S: save pending changes\nCtrl/Cmd+F: search\nCtrl/Cmd+N / O: new / open project\nF5: rescan local sources\nF11: full screen");
        tabs.SelectedIndex = googleDrive ? 1 : 0;
        var close = new Button { Content = "Close", IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => Close();
        var layout = new Grid { RowDefinitions = new("*,Auto"), Margin = new Thickness(20), RowSpacing = 12 };
        layout.Children.Add(tabs); Grid.SetRow(close, 1); layout.Children.Add(close); Content = layout;
    }
}

public sealed class DriveSetupWindow : Window
{
    public DriveSetupWindow()
    {
        Title = "Google Drive unavailable"; Width = 580; Height = 430; MinWidth = 420; MinHeight = 320; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var body = new StackPanel { Spacing = 14 };
        body.Children.Add(new TextBlock { Text = "Google Drive isn't enabled in this copy", FontSize = 23, TextWrapping = TextWrapping.Wrap });
        body.Children.Add(new TextBlock { Text = "The app provider needs to enable Google sign-in before you can connect. Ask whoever supplied or manages Album Selector for a Google Drive-enabled build.", TextWrapping = TextWrapping.Wrap, LineHeight = 23 });
        body.Children.Add(new TextBlock { Text = "For publicly shared photographs, close this message and choose Open public Drive link in the sidebar. This uses an app API key instead of Google sign-in. Local folders are also ready to use.", TextWrapping = TextWrapping.Wrap, LineHeight = 23 });
        var local = new Button { Name = "UseLocalFolder", Content = "Add a local folder", Classes = { "accent" } };
        var help = new Button { Name = "ReadDriveHelp", Content = "Read Google Drive help" };
        var close = new Button { Name = "CloseDriveSetup", Content = "Close", IsCancel = true };
        local.Click += (_, _) => Close(true); close.Click += (_, _) => Close(false);
        help.Click += async (_, _) => await new HelpWindow(true).ShowDialog(this);
        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var button in new[] { local, help, close }) { button.Margin = new Thickness(0, 4, 8, 0); actions.Children.Add(button); }
        var layout = new Grid { RowDefinitions = new("*,Auto"), Margin = new Thickness(24), RowSpacing = 12 };
        layout.Children.Add(new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        Grid.SetRow(actions, 1); layout.Children.Add(actions); Content = layout;
    }
}
