namespace AscendantEmpire.BackendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// One Asset a Distribution holds, described once for every amount that names it.
/// </summary>
/// <remarks>
/// The same rule <see cref="PlayerMapResourceType"/> follows, and for the same reason: a forest's woods repeat across every wooded tile in sight, so naming
/// each one here costs one row rather than one per tile.
/// </remarks>
public record PlayerMapResourceAsset
{
    public required int Id { get; init; }

    /// <summary>
    /// What the Player calls the Asset, e.g. "Oak".
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// The Asset's catalogue image, as a root-relative URL.
    /// </summary>
    /// <remarks>
    /// Non-nullable, unlike a MapResourceType's: every Asset is required to carry a path, and an Asset whose path is empty falls back to a generic glyph
    /// where it is drawn rather than being left off the tile.
    /// </remarks>
    public required string IconPath { get; init; }
}
