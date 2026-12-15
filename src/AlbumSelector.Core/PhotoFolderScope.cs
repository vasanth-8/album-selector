namespace AlbumSelector.Core;

/// <summary>A folder is identified by its source and complete relative path, never by its display name.</summary>
public sealed record PhotoFolderScope(string SourceId, string RelativePath)
{
    public bool Contains(Photo photo)
    {
        if (photo.SourceId != SourceId) return false;
        string scope = RelativePath.Replace('\\', '/'), path = photo.Folder;
        return scope.Length == 0 || path == scope || path.StartsWith(scope + "/", StringComparison.Ordinal);
    }
}
