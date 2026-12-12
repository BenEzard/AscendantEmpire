using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

namespace AscendantEmpire.Domain.Entities.Technologies;

/// <summary>
/// Something a Player must have done in the world before a Technology becomes available, beyond discovering its prerequisites.
/// </summary>
/// <remarks>
/// <para>
/// Not to be confused with a Technology's bucket figures, such as <see cref="Technology.DirectedRequired"/>. Those are points that discover a Technology the Player can
/// already see; this decides whether they can see it at all.
/// </para>
/// <para>
/// Authored catalogue data, the same in every game. Progress is not stored per Player: <c>IPlayerTechnologyAvailabilityService</c> counts it when it reconciles.
/// </para>
/// </remarks>
public class TechnologyRequirement
{
    /// <summary>
    /// Surrogate key, because the natural key includes nullable filters.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The Technology being gated.
    /// </summary>
    public int TechnologyId { get; set; }

    /// <summary>
    /// What is counted.
    /// </summary>
    public TechnologyRequirementKind Kind { get; set; }

    /// <summary>
    /// How many are needed. At least one.
    /// </summary>
    public int RequiredCount { get; set; }

    /// <summary>
    /// Only count what stands on this biome, or <see langword="null"/> for any.
    /// </summary>
    public BiomeType? BiomeTypeId { get; set; }

    /// <summary>
    /// Only count what stands on this geography, or <see langword="null"/> for any. Where both filters are set, one tile must match both.
    /// </summary>
    public CampaignMapGeographyType? CampaignMapGeographyTypeId { get; set; }

    public Technology Technology { get; set; } = null!;
}
