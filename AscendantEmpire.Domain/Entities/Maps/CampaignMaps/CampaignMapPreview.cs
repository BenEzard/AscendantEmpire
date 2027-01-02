namespace AscendantEmpire.Domain.Entities.Maps.CampaignMaps;

/// <summary>
/// The rendered preview images of a gallery map, cached so they are not redrawn on every view.
/// </summary>
/// <remarks>
/// Held as bytes rather than as file paths, because a path only means something on the machine that wrote it. The images are a few KB each.
/// </remarks>
public class CampaignMapPreview
{
    public int CampaignMapGalleryIndexId { get; set; }

    public required byte[] GeographyPng { get; set; }

    public required byte[] BiomePng { get; set; }

    public DateTime RenderedAtUtc { get; set; }

    /// <summary>
    /// The <see cref="CampaignMapGalleryIndex.PreviewVersion"/> these images were drawn from.
    /// </summary>
    public int SourcePreviewVersion { get; set; }

    /// <summary>
    /// The version of the rendering code that drew these images.
    /// </summary>
    public int RendererVersion { get; set; }

    public CampaignMapGalleryIndex? Index { get; set; }
}
