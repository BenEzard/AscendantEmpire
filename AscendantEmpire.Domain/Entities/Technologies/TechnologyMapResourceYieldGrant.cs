using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Domain.Entities.Technologies;

/// <summary>
/// One bonus a Technology grants when it is discovered to what a Settlement's harvest of a MapResourceType can give.
/// </summary>
/// <remarks>
/// <para>
/// The harvest rolls between nothing and the sum of a Player's bonuses each Round. See "MapResources on the territory" in <c>docs/design/settlements.md</c>.
/// </para>
/// <para>
/// Authored catalogue data. A Player's <c>PlayerMapResourceModifier</c> rows for <c>MaximumYieldBonus</c> are derived from it by <c>IPlayerTechnologyYieldModifierService</c>,
/// as <see cref="TechnologyYieldModifierGrant"/> is for tile yields.
/// </para>
/// </remarks>
public class TechnologyMapResourceYieldGrant
{
    /// <summary>
    /// Surrogate key, since the natural key includes the nullable <see cref="BiomeTypeId"/> and <see cref="CampaignMapGeographyTypeId"/>.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The Technology whose discovery grants this bonus.
    /// </summary>
    public int TechnologyId { get; set; }

    public int MapResourceTypeId { get; set; }

    /// <summary>
    /// The Biome the bonus applies on, or <see langword="null"/> for every Biome.
    /// </summary>
    public BiomeType? BiomeTypeId { get; set; }

    /// <summary>
    /// The Geography the bonus applies on, or <see langword="null"/> for every Geography.
    /// </summary>
    public CampaignMapGeographyType? CampaignMapGeographyTypeId { get; set; }

    /// <summary>
    /// What this adds to the most the harvest can give, in percentage points, stored scaled by <c>ScaledPercent.Scale</c> (1,000 = 100 points). Always above 0.
    /// </summary>
    public long MaximumBonus { get; set; }

    public Technology Technology { get; set; } = null!;

    public MapResourceType MapResourceType { get; set; } = null!;
}
