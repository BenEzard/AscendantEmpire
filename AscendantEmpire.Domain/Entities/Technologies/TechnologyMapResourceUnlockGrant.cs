namespace AscendantEmpire.Domain.Entities.Technologies;

/// <summary>
/// One MapResourceType, or one layer of it, that a Technology unlocks when it is discovered.
/// </summary>
/// <remarks>
/// <para>
/// Unlocking reveals nothing by itself: the deposit must still be found. See "Discovery" in <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// <para>
/// Authored catalogue data. A Player's <c>PlayerMapResourceSwitch</c> rows are derived from it by <c>IPlayerMapResourceResearchService</c>. Separate from
/// <see cref="TechnologyGrant"/>, which cannot name a layer, and whose grant of a type lets a Player extract it rather than find it.
/// </para>
/// </remarks>
public class TechnologyMapResourceUnlockGrant
{
    /// <summary>
    /// Surrogate key, since the natural key includes the nullable <see cref="LayerNumber"/>.
    /// </summary>
    public int Id { get; set; }

    public int TechnologyId { get; set; }

    public int MapResourceTypeId { get; set; }

    /// <summary>
    /// The layer unlocked, from 2 down, or <see langword="null"/> for the type itself. Layer 1 is locked through its type.
    /// </summary>
    public int? LayerNumber { get; set; }

    public Technology Technology { get; set; } = null!;
}
