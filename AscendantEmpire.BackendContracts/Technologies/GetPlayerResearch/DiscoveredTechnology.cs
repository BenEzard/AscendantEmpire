namespace AscendantEmpire.BackendContracts.Technologies.GetPlayerResearch;

/// <summary>
/// One technology the Player has finished, and when.
/// </summary>
public record DiscoveredTechnology
{
    public required int TechnologyId { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>
    /// The Round it was discovered in. Zero where it was granted at game setup.
    /// </summary>
    public required int DiscoveredOnRound { get; init; }
}
