namespace GUI.Types.PackageViewer.ThumbnailRenderers;

/// <summary>
/// Edge length in pixels of a thumbnail in the package file grid, the member order is the slider order.
/// </summary>
public enum ThumbnailSizes : int
{
    Tiny = 24,
    Small = 64,
    Medium = 128,
    Big = 192,
    Huge = 256,
}
