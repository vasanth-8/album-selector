using System.Security.Cryptography;
using System.Text;

namespace AlbumSelector.Core;

public static class PhotoTags
{
    private static readonly string[] Palette = ["#77518D", "#276879", "#486B37", "#92532F", "#405F97", "#8B4562", "#62632B", "#466C68", "#705B91", "#805B35", "#875247", "#4A6380"];
    public static string Key(string value) => value.Trim().Normalize(NormalizationForm.FormKC).ToUpperInvariant();
    public static IReadOnlyList<string> Parse(string? text)
    {
        var used = new HashSet<string>(StringComparer.Ordinal); var result = new List<string>();
        foreach (string tag in (text ?? "").Split([',', ';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (used.Add(Key(tag))) result.Add(PhotoLabels.Title(tag));
        return result;
    }
    public static bool Contains(Photo photo, string tag) => Parse(photo.Tags).Any(value => Key(value) == Key(tag));
    public static IReadOnlyList<string> Names(IEnumerable<Photo> photos) => Parse(string.Join(',', photos.Select(p => p.Tags))).OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToArray();
    public static string Colour(string tag) => Palette[SHA256.HashData(Encoding.UTF8.GetBytes(Key(tag)))[0] % Palette.Length];
}
