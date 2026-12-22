namespace AscendantEmpire.Application.Features.Maps.MapGallery.Classes.Export;

/// <summary>
/// A MapResource placed on a tile, in the export.
/// </summary>
/// <remarks>
/// Names its type by code and its scenario by number, so an export survives a catalogue whose ids differ.
/// </remarks>
public class MapExportMapResource
{
    /// <summary>
    /// Row-major tile index: Y * Width + X (0-based).
    /// </summary>
    public int RelativeId { get; init; }

    public byte Slot { get; init; }

    public required string MapResourceTypeCode { get; init; }

    /// <summary>
    /// The starting quantity as the whole number seen in the UI, or <see langword="null"/> to roll it at game setup.
    /// </summary>
    public int? InitialQuantity { get; init; }

    /// <summary>
    /// The pinned Distribution scenario's number within its type, or <see langword="null"/> to pick one at game setup.
    /// </summary>
    public int? DistributionScenarioNumber { get; init; }
}
