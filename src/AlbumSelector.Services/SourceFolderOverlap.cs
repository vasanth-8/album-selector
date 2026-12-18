using AlbumSelector.Core;

namespace AlbumSelector.Services;

/// <summary>Compares original folder locations, never image bytes or private import copies.</summary>
public static class SourceFolderOverlap
{
    public static bool TryRelative(PhotoSource parent, PhotoSource child, out string relative)
    {
        relative = "";
        if (parent.Kind != child.Kind || parent.Kind is not ("local" or "mobile-folder")) return false;
        var a = Location(parent.Location); var b = Location(child.Location);
        if (a is null || b is null) return false;
        var comparison = a.StartsWith("file:") && OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (b.Equals(a, comparison)) return true;
        if (!b.StartsWith(a.TrimEnd('/') + "/", comparison)) return false;
        relative = b[(a.TrimEnd('/').Length + 1)..]; return true;
    }

    private static string? Location(string value)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            if (uri.IsFile) return "file:" + Path.GetFullPath(uri.LocalPath).Replace('\\', '/').TrimEnd('/');
            if (uri.Scheme == "content")
            {
                var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                int index = Array.LastIndexOf(parts, "document");
                if (index < 0) index = Array.IndexOf(parts, "tree");
                if (index >= 0 && index + 1 < parts.Length)
                {
                    string document = Uri.UnescapeDataString(parts[index + 1]);
                    // Opaque provider IDs cannot establish folder ancestry.
                    if (document.Contains(':')) return "content:" + uri.Authority + "/" + document.TrimEnd('/');
                }
                return null;
            }
        }
        return Path.IsPathFullyQualified(value) ? "file:" + Path.GetFullPath(value).Replace('\\', '/').TrimEnd('/') : null;
    }
}
