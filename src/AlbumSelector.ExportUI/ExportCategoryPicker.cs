using AlbumSelector.Core;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlbumSelector.ExportUI;

public sealed record CategoryChoice(string Label, CategoryMode Mode)
{
    public override string ToString() => Label;
}

public sealed class ExportCategoryPicker : StackPanel
{
    public static readonly CategoryChoice[] Common = [new("Full folder path", CategoryMode.Hierarchy), new("Parent folder only", CategoryMode.ParentFolder), new("Top-level folder only", CategoryMode.FirstLevel), new("Assigned category", CategoryMode.Manual)];
    public static readonly CategoryChoice[] Other = [new("First N folder levels", CategoryMode.Depth), new("Folder names joined into one category", CategoryMode.JoinedFolders), new("Capture date", CategoryMode.CaptureDate), new("Rating", CategoryMode.Rating), new("Colour label", CategoryMode.Colour), new("Source name", CategoryMode.Source)];
    private readonly ComboBox choice = new() { Name = "CategoryChoice", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox other = new() { Name = "OtherCategoryChoice", ItemsSource = Other, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch, IsVisible = false };
    private readonly NumericUpDown depth = new() { Name = "CategoryDepth", Minimum = 1, Maximum = 32, Value = 2, IsVisible = false };
    private readonly TextBlock help = new() { Name = "CategoryExample", TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    public event Action? OptionsChanged;
    public CategoryOptions Options
    {
        get => new(choice.SelectedIndex == Common.Length ? ((CategoryChoice)other.SelectedItem!).Mode : ((CategoryChoice)choice.SelectedItem!).Mode, (int)(depth.Value ?? 2));
        set
        {
            var mode = value.Mode; depth.Value = mode == CategoryMode.FirstTwoLevels ? 2 : value.Depth;
            if (mode == CategoryMode.FirstTwoLevels) mode = CategoryMode.Depth;
            int index = Array.FindIndex(Common, c => c.Mode == mode);
            if (index >= 0) choice.SelectedIndex = index;
            else if (mode == CategoryMode.Flat) choice.SelectedIndex = 0;
            else { other.SelectedItem = Other.FirstOrDefault(c => c.Mode == mode) ?? Other[0]; choice.SelectedIndex = Common.Length; }
            Update();
        }
    }
    public ExportCategoryPicker()
    {
        Spacing = 8;
        choice.ItemsSource = Common.Concat([new CategoryChoice("Other grouping…", CategoryMode.Depth)]).ToArray(); choice.SelectedIndex = 0;
        Children.Add(choice); Children.Add(other); Children.Add(depth); Children.Add(help);
        choice.SelectionChanged += (_, _) => Update(); other.SelectionChanged += (_, _) => Update(); depth.ValueChanged += (_, _) => Update(); Update();
    }
    private void Update()
    {
        other.IsVisible = choice.SelectedIndex == Common.Length;
        depth.IsVisible = Options.Mode == CategoryMode.Depth;
        string explanation = Options.Mode switch
        {
            CategoryMode.Hierarchy => "Keep all folders beneath the imported source.",
            CategoryMode.ParentFolder => "Use only the folder directly containing the photograph: Wedding/Candid/photo.jpg becomes Candid/photo.jpg. Photos directly inside an imported folder use that folder's name. If a phone photo picker provides no original folder information, use Assigned category instead.",
            CategoryMode.FirstLevel => "Use only the first folder beneath the imported source.",
            CategoryMode.Manual => "Use the category you assigned while reviewing photographs.",
            CategoryMode.Depth => "Keep the first N folders. This replaces the separate first-two-levels option.",
            CategoryMode.JoinedFolders => "Combine folder names into a single category instead of nested folders.",
            CategoryMode.CaptureDate => "Group by capture date; missing dates use Unknown date.",
            CategoryMode.Rating => "Group by your star rating.",
            CategoryMode.Colour => "Group by your assigned colour label.",
            _ => "Group by imported source name."
        };
        var sample = new Photo { RelativePath = "Wedding/Reception/Candid/photo.jpg", Category = "Album favourites", CaptureUtc = new DateTime(2026, 11, 15), Rating = 5, Colour = "Gold", SourceName = "Camera A" };
        help.Text = explanation + "\nExample: Wedding/Reception/Candid/photo.jpg → " + CategoryMapper.Map(sample, Options) + "/photo.jpg";
        OptionsChanged?.Invoke();
    }
}

public static class ExportTypeHelp
{
    public static string Describe(string format) => format.ToLowerInvariant() switch
    {
        "csv" => "CSV: a spreadsheet-friendly filename list. Example: Filename → photo.jpg. Category and detailed columns are optional.",
        "txt" => "TXT: a simple text list, one filename per line. With grouping enabled: [Candid], followed by photo.jpg.",
        "xlsx" => "XLSX: an Excel workbook. Grouping creates category tabs, for example Candid with photo.jpg listed inside.",
        "json" => "JSON: structured selection data for another app. Simple example: {\"photos\":[{\"Filename\":\"photo.jpg\"}]}.",
        "pdf" => "PDF: a printable filename list, with category headings when grouping is enabled. Example: Candid heading, followed by photo.jpg.",
        "contact" => "PDF contact sheet: small photo previews with filenames for visual review or printing. Example: a thumbnail labelled photo.jpg.",
        "zip" => "ZIP: copies of untouched originals in one archive. With parent-folder grouping: Photos/Candid/photo.jpg. Includes an export manifest.",
        _ => "Copy originals: copy untouched photographs to your chosen folder. Grouping off: photo.jpg. Parent-folder grouping: Candid/photo.jpg. Conflicts are resolved before copying."
    };
}

public sealed class ExportGroupingControl : StackPanel
{
    public CheckBox Organise { get; } = new() { Name = "OrganiseExportFolders", Content = "Organise into category folders", IsChecked = false };
    public CheckBox Details { get; } = new() { Name = "IncludeExportMetadata", Content = "Include detailed metadata (CSV, XLSX and JSON)", IsChecked = false };
    public ExportCategoryPicker Picker { get; } = new() { Name = "ExportCategoryPicker", IsEnabled = false };
    public CategoryOptions Options => Organise.IsChecked == true ? Picker.Options : new(CategoryMode.Flat);
    public ExportGroupingControl(string format)
    {
        Spacing = 12;
        Children.Add(new TextBlock { Text = ExportTypeHelp.Describe(format), TextWrapping = TextWrapping.Wrap });
        Children.Add(Organise); Children.Add(Picker);
        if (format is "csv" or "xlsx" or "json") Children.Add(Details);
        Organise.IsCheckedChanged += (_, _) => Picker.IsEnabled = Organise.IsChecked == true;
    }
}
