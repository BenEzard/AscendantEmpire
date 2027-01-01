namespace AscendantEmpire.Domain.Entities.Technologies;

/// <summary>
/// One change a Technology makes, when it is discovered, to the Discovery Likelihood of a MapResourceType or of every type in a MapResourceCategory.
/// </summary>
/// <remarks>
/// Authored catalogue data. A Player's <c>PlayerMapResourceModifier</c> rows for <c>DiscoveryLikelihood</c> are derived from it by <c>IPlayerMapResourceResearchService</c>.
/// </remarks>
public class TechnologyMapResourceDiscoveryGrant
{
    /// <summary>
    /// Surrogate key, since the natural key includes the nullable <see cref="MapResourceTypeId"/> and <see cref="MapResourceCategoryId"/>.
    /// </summary>
    public int Id { get; set; }

    public int TechnologyId { get; set; }

    /// <summary>
    /// The type affected, or <see langword="null"/> where <see cref="MapResourceCategoryId"/> is set. Exactly one of the two is.
    /// </summary>
    public int? MapResourceTypeId { get; set; }

    /// <summary>
    /// The category affected, including any type added to it later, or <see langword="null"/> where <see cref="MapResourceTypeId"/> is set.
    /// </summary>
    public int? MapResourceCategoryId { get; set; }

    /// <summary>
    /// Percentage points added, stored scaled by <c>ScaledPercent.Scale</c> (1,000 = 100 points). Negative for a penalty.
    /// </summary>
    public long FlatValue { get; set; }

    /// <summary>
    /// A percentage of the base Likelihood added, stored scaled by <c>ScaledPercent.Scale</c> (1,000 = 100%). Negative for a penalty.
    /// </summary>
    public long PercentValue { get; set; }

    public Technology Technology { get; set; } = null!;
}
