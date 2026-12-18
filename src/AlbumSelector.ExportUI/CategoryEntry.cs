using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.Controls.Primitives;

namespace AlbumSelector.ExportUI;

/// <summary>Suggests project categories as the user types and allows new category names.</summary>
public sealed class CategoryEntry : StackPanel
{
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<CategoryEntry, string?>(nameof(Text), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<IEnumerable<string>?> SuggestionsProperty = AvaloniaProperty.Register<CategoryEntry, IEnumerable<string>?>(nameof(Suggestions));
    public static readonly StyledProperty<string> HintProperty = AvaloniaProperty.Register<CategoryEntry, string>(nameof(Hint), "Type to search existing categories. Choose one, or type a new name and press Add or Enter. Changes save automatically. Use ▾ to browse all.");
    public static readonly StyledProperty<bool> CommitOnInputProperty = AvaloniaProperty.Register<CategoryEntry, bool>(nameof(CommitOnInput));
    public static readonly StyledProperty<string?> ContextKeyProperty = AvaloniaProperty.Register<CategoryEntry, string?>(nameof(ContextKey));
    public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public IEnumerable<string>? Suggestions { get => GetValue(SuggestionsProperty); set => SetValue(SuggestionsProperty, value); }
    public string Hint { get => GetValue(HintProperty); set => SetValue(HintProperty, value); }
    public bool CommitOnInput { get => GetValue(CommitOnInputProperty); set => SetValue(CommitOnInputProperty, value); }
    public string? ContextKey { get => GetValue(ContextKeyProperty); set => SetValue(ContextKeyProperty, value); }
    private AutoCompleteBox? input;
    private Button? add;
    private bool synchronizing;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (input is null) return;
        if ((change.Property == TextProperty && input.Text != Text) || change.Property == ContextKeyProperty)
        {
            synchronizing = true;
            try { input.Text = Text; } finally { synchronizing = false; }
            if (change.Property == ContextKeyProperty) input.IsDropDownOpen = false;
        }
        if (change.Property == TextProperty || change.Property == SuggestionsProperty || change.Property == CommitOnInputProperty || change.Property == ContextKeyProperty) UpdateAdd();
    }

    private void UpdateAdd()
    {
        if (add is null || input is null) return;
        string name = input.Text?.Trim() ?? "";
        bool exists = Suggestions?.Any(c => string.Equals(c.Trim(), name, StringComparison.OrdinalIgnoreCase)) == true;
        add.IsVisible = !CommitOnInput && name.Length > 0 && name != Text && !exists;
        add.Content = "Add";
        ToolTip.SetTip(add, $"Add category “{name}”");
        input.Padding = new Thickness(10, 6, add.IsVisible ? 92 : 36, 6);
    }

    private void Commit()
    {
        if (input is null) return;
        string name = input.Text?.Trim() ?? "";
        name = Suggestions?.FirstOrDefault(c => string.Equals(c.Trim(), name, StringComparison.OrdinalIgnoreCase)) ?? name;
        SetCurrentValue(TextProperty, name); input.IsDropDownOpen = false; UpdateAdd();
    }

    public CategoryEntry()
    {
        Spacing = 4;
        var choices = new AutoCompleteBox
        {
            Name = "CategoryChoices",
            PlaceholderText = "Choose or type a category",
            MinimumPrefixLength = 0,
            MinimumPopulateDelay = TimeSpan.Zero,
            IsTextCompletionEnabled = false,
            FilterMode = AutoCompleteFilterMode.Contains,
            Padding = new Thickness(10, 6, 36, 6),
            MinHeight = 40,
            MaxDropDownHeight = 240,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            ItemTemplate = new FuncDataTemplate<string>((name, _) => new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap })
        };
        input = choices;
        choices.Bind(AutoCompleteBox.ItemsSourceProperty, new Binding(nameof(Suggestions)) { Source = this });
        Avalonia.Automation.AutomationProperties.SetName(choices, "Choose or type a category");
        ToolTip.SetTip(choices, "Choose a category already used in this project. You can also type a new name.");
        choices.TextChanged += (_, _) =>
        {
            choices.FilterMode = AutoCompleteFilterMode.Contains;
            if (!synchronizing)
            {
                if (CommitOnInput) SetCurrentValue(TextProperty, choices.Text);
                else if (!string.IsNullOrWhiteSpace(choices.Text) && Suggestions?.Any(c => string.Equals(c, choices.Text, StringComparison.OrdinalIgnoreCase)) == true)
                    SetCurrentValue(TextProperty, Suggestions.First(c => string.Equals(c, choices.Text, StringComparison.OrdinalIgnoreCase)));
            }
            UpdateAdd();
        };
        choices.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter) Dispatcher.UIThread.Post(Commit);
            else if (e.Key == Key.Escape) { choices.Text = Text; choices.IsDropDownOpen = false; UpdateAdd(); }
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        var browse = new Button { Name = "BrowseCategories", Width = 30, Height = 34, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), Margin = new Thickness(2), Focusable = false, Background = Brushes.Transparent, BorderThickness = new Thickness(0), HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center };
        var chevron = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M0,0 L4,4 L8,0"), Width = 10, Height = 6, StrokeThickness = 1.5, Stretch = Stretch.Uniform, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        chevron.Bind(Avalonia.Controls.Shapes.Shape.StrokeProperty, browse.GetObservable(Button.ForegroundProperty)); browse.Content = chevron;
        Avalonia.Automation.AutomationProperties.SetName(browse, "Show all project categories");
        ToolTip.SetTip(browse, "Browse all categories used in this project");
        browse.Click += (_, _) =>
        {
            bool open = !choices.IsDropDownOpen;
            choices.Focus(); choices.FilterMode = AutoCompleteFilterMode.None;
            choices.IsDropDownOpen = open;
            if (open) choices.PopulateComplete();
        };
        var field = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,34") };
        Grid.SetColumnSpan(choices, 3); field.Children.Add(choices); Grid.SetColumn(browse, 2); field.Children.Add(browse);
        add = new Button { Name = "AddCategory", IsVisible = false, Width = 52, Height = 34, MinWidth = 0, MinHeight = 0, Padding = new Thickness(6, 2), Margin = new Thickness(2), Focusable = false, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center };
        add.Click += (_, _) => Commit(); Grid.SetColumn(add, 1); field.Children.Add(add);
        choices.TemplateApplied += (_, e) =>
        {
            if (e.NameScope.Find<Popup>("PART_Popup") is { } popup) popup.OverlayInputPassThroughElement = field;
        };
        Children.Add(field);
        var hint = new TextBlock { FontSize = 11, Opacity = .7, TextWrapping = TextWrapping.Wrap };
        hint.Bind(TextBlock.TextProperty, new Binding(nameof(Hint)) { Source = this }); Children.Add(hint);
    }
}
