namespace AlbumSelector.Core;

public static class CategoryMapper
{
    public static string Map(Photo photo, CategoryOptions options)
    {
        // Mobile picker imports use a storage-identity prefix, not an original folder name.
        var folders = photo.SourceId == "mobile-imports" ? [] : photo.Folder.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var category = options.Mode switch
        {
            CategoryMode.Hierarchy => string.Join('/', folders),
            CategoryMode.FirstLevel => folders.FirstOrDefault() ?? "",
            CategoryMode.ParentFolder => folders.LastOrDefault() ?? (photo.SourceId != "mobile-imports" && photo.SourceName != photo.Name ? photo.SourceName : ""),
            CategoryMode.FirstTwoLevels => string.Join('/', folders.Take(2)),
            CategoryMode.Depth => string.Join('/', folders.Take(Math.Clamp(options.Depth, 1, 32))),
            CategoryMode.Flat => "",
            CategoryMode.Manual => photo.Category,
            CategoryMode.JoinedFolders => string.Join(options.Separator, folders),
            CategoryMode.CaptureDate => photo.CaptureUtc?.ToString("yyyy-MM-dd") ?? "Unknown date",
            CategoryMode.Rating => $"{photo.Rating} stars",
            CategoryMode.Colour => photo.Colour,
            CategoryMode.Source => photo.SourceName,
            _ => ""
        };
        return string.Join('/', category.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries).Select(SafeSegment));
    }

    public static string SafeSegment(string input)
    {
        var chars = input.Normalize().Select(c => c < 32 || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray();
        var result = new string(chars).Trim().TrimEnd('.', ' ');
        if (result is "" or "." or "..") return "Uncategorised";
        var stem = result.Split('.')[0].ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" ||
            (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && char.IsAsciiDigit(stem[3]))) result = "_" + result;
        var safe = new System.Text.StringBuilder(); int bytes = 0;
        foreach (var rune in result.EnumerateRunes())
        {
            if (safe.Length + rune.Utf16SequenceLength > 120 || bytes + rune.Utf8SequenceLength > 200) break;
            safe.Append(rune.ToString()); bytes += rune.Utf8SequenceLength;
        }
        return safe.ToString();
    }
}
