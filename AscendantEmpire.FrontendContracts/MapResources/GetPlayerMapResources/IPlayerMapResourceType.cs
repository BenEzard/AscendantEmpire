namespace AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// One kind of MapResource, described once for every entry that names it.
/// </summary>
public interface IPlayerMapResourceType
{
    int Id { get; }

    /// <summary>
    /// The type's stable catalogue code, e.g. "Berry".
    /// </summary>
    string Code { get; }

    string DisplayName { get; }

    /// <summary>
    /// The image to draw on the tile, or <see langword="null"/> for a type that is already said by its Biome.
    /// </summary>
    string? IconPath { get; }

    /// <summary>
    /// The technology that would let the Player extract the type, or <see langword="null"/> when nothing is stopping them.
    /// </summary>
    string? RequiredTechnologyName { get; }
}
