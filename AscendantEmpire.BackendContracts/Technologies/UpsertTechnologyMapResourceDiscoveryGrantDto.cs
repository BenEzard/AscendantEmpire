namespace AscendantEmpire.BackendContracts.Technologies;

/// <summary>
/// One change a Technology makes to the Discovery Likelihood of a MapResourceType or a whole MapResourceCategory, as a designer authors it.
/// </summary>
/// <remarks>
/// Exactly one of <see cref="MapResourceTypeCode"/> and <see cref="MapResourceCategoryCode"/> is set, and at least one of the values is not 0. Either value may be negative.
/// </remarks>
public record UpsertTechnologyMapResourceDiscoveryGrantDto
{
    public string? MapResourceTypeCode { get; init; }

    public string? MapResourceCategoryCode { get; init; }

    /// <summary>
    /// Whole percentage points added to the Likelihood: 5 turns 10% into 15%.
    /// </summary>
    public int FlatValue { get; init; }

    /// <summary>
    /// A whole percentage of the base Likelihood added to it: 50 turns 10% into 15%.
    /// </summary>
    public int PercentValue { get; init; }
}
