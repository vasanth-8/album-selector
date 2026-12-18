using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace AlbumSelector.App;

public static class Dialogs
{
    public static async Task Message(Window owner, string title, string message)
    {
        var dialog = Create(title, 600, 400);
        var close = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => dialog.Close();
        var panel = new DockPanel { Margin = new Thickness(24), LastChildFill = true };
        DockPanel.SetDock(close, Dock.Bottom); panel.Children.Add(close);
        panel.Children.Add(new ScrollViewer { Content = new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap, LineHeight = 23 } });
        dialog.Content = panel; await dialog.ShowDialog(owner);
    }
    public static Window Create(string title, double width = 560, double height = 350) => new AlbumSelector.ExportUI.ScreenAwareWindow()
    { Title = title, Width = width, Height = height, MinWidth = 400, MinHeight = 240, WindowStartupLocation = WindowStartupLocation.CenterOwner };

    public static async Task<string?> Prompt(Window owner, string title, string hint, string initial = "")
    {
        var dialog = Create(title); string? result = null;
        var input = new TextBox { Text = initial, PlaceholderText = hint, Margin = new Thickness(0, 18) };
        var ok = new Button { Content = "Continue", Classes = { "accent" } }; var cancel = new Button { Content = "Cancel" };
        ok.Click += (_, _) => { result = input.Text; dialog.Close(); }; cancel.Click += (_, _) => dialog.Close();
        dialog.Content = new StackPanel { Margin = new Thickness(28), Spacing = 12, Children = { new TextBlock { Text = hint, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, input, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { ok, cancel } } } };
        await dialog.ShowDialog(owner); return result;
    }
}
