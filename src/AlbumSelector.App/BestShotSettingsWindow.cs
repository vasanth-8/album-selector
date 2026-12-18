using AlbumSelector.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlbumSelector.App;

public sealed class BestShotSettingsWindow : AlbumSelector.ExportUI.ScreenAwareWindow
{
    public BestShotOptions? SelectedOptions { get; private set; }
    public BestShotSettingsWindow(BestShotOptions current)
    {
        Title = "Best Shot Finder · Analysis settings"; Width = 660; Height = 720; MinWidth = 540; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var names = new NameScope(); NameScope.SetNameScope(this, names);
        this.Bind(BackgroundProperty, this.GetResourceObservable("ShellBackground"));
        var mode = new ComboBox { Name = "AnalysisMode", ItemsSource = new[] { "Automatic content detection", "Human-focused analysis", "Object and scene-focused analysis", "General image-quality analysis (no models)" }, SelectedIndex = (int)current.Mode, HorizontalAlignment = HorizontalAlignment.Stretch };
        names.Register("AnalysisMode", mode);
        var hardware = new ComboBox { ItemsSource = new[] { "Automatic · test available local providers", "CPU only" }, SelectedIndex = (int)current.Hardware, HorizontalAlignment = HorizontalAlignment.Stretch };
        var moment = new NumericUpDown { Value = (decimal)current.MomentSeconds, Minimum = 0, Maximum = 86400, Increment = 30 };
        var weights = new Dictionary<QualityMetric, NumericUpDown>();
        var panel = new StackPanel
        {
            Margin = new Thickness(28),
            Spacing = 12,
            Children =
        {
            new TextBlock { Text = "Review every kind of photograph", FontSize = 23 }, mode, hardware,
            new TextBlock { Text = "Automatic mode combines person/object detection, scene and subject representations, and faces when available. All modes assess unique images. General quality runs offline without loading models.", TextWrapping = TextWrapping.Wrap, Opacity = .7 },
            new TextBlock { Text = "Moment window (seconds)" }, moment,
            new TextBlock { Text = "Scoring weights", FontSize = 18 },
            new TextBlock { Text = "Weights are redistributed over available metrics and normalised to 100%. No face is never a quality penalty. Eye openness is unavailable with the installed models.", TextWrapping = TextWrapping.Wrap, Opacity = .7 }
        }
        };
        foreach (var metric in Enum.GetValues<QualityMetric>())
        {
            var input = new NumericUpDown { Value = (decimal)current.Weights.GetValueOrDefault(metric), Minimum = 0, Maximum = 1000, Increment = 1, Width = 120 };
            weights[metric] = input;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { new TextBlock { Text = metric.ToString(), VerticalAlignment = VerticalAlignment.Center }, input } };
            Grid.SetColumn(input, 1); panel.Children.Add(row);
        }
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.OrangeRed }; panel.Children.Add(error);
        var start = new Button { Name = "StartAnalysis", Content = "Analyse photographs", Classes = { "accent" } };
        names.Register("StartAnalysis", start);
        var reset = new Button { Content = "Reset weights" };
        reset.Click += (_, _) => { foreach (var pair in BestShotOptions.DefaultWeights()) weights[pair.Key].Value = (decimal)pair.Value; };
        start.Click += (_, _) =>
        {
            try
            {
                var options = new BestShotOptions
                {
                    Mode = (AnalysisMode)mode.SelectedIndex,
                    Hardware = (InferencePreference)hardware.SelectedIndex,
                    MomentSeconds = (double)(moment.Value ?? 120),
                    CandidateLimit = current.CandidateLimit,
                    SceneThreshold = current.SceneThreshold,
                    SubjectThreshold = current.SubjectThreshold,
                    Weights = weights.ToDictionary(w => w.Key, w => (double)(w.Value.Value ?? 0))
                };
                options.Validate(); SelectedOptions = options; Close();
            }
            catch (ArgumentException exception) { error.Text = exception.Message; }
        };
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { start, reset } });
        Content = new ScrollViewer { Content = panel };
    }
}
