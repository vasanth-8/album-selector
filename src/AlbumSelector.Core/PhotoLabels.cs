using System.Globalization;
using System.Text;

namespace AlbumSelector.Core;

public static class PhotoLabels
{
    public static string Title(string? value) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase((value ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant());
    public static string Category(string? value) => Title(value).Trim();
    public static string Tags(string? value) => string.Join(", ", PhotoTags.Parse(value));
}
