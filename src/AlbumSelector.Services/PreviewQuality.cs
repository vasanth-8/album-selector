namespace AlbumSelector.Services;

public static class PreviewQuality
{
    public const int StandardEdge = 1280;
    public const int HdEdge = 4096;
    private const long LowMemoryBytes = 2L * 1024 * 1024 * 1024;
    public static int Edge(bool hd) => !hd ? StandardEdge :
        GC.GetGCMemoryInfo().TotalAvailableMemoryBytes is > 0 and < LowMemoryBytes ? 2560 : HdEdge;
}
