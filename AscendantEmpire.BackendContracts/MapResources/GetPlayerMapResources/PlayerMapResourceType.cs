namespace AscendantEmpire.BackendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// One kind of MapResource, described once for every entry that names it.
/// </summary>
/// <remarks>
/// Sent alongside the entries rather than in place of them, so a tile is still drawn without the client first fetching the catalogue — the response remains
/// self-sufficient, it just says each type's name and icon once instead of per tile. One row per type also makes it impossible for the response to describe
/// the same type two different ways.
/// </remarks>
public record PlayerMapResourceType
{
    public required int Id { get; init; }

    /// <summary>
    /// The type's stable catalogue code, e.g. "Berry".
    /// </summary>
    public required string Code { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>
    /// The image to draw on the tile, or <see langword="null"/> for a type that is already said by its Biome.
    /// </summary>
    public required string? IconPath { get; init; }

    /// <summary>
    /// The technology that would let the Player extract the type, or <see langword="null"/> when nothing is stopping them.
    /// </summary>
    public string? RequiredTechnologyName { get; init; }
}
