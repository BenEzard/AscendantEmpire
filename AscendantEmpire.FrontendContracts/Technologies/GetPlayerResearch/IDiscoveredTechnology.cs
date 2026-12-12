namespace AscendantEmpire.FrontendContracts.Technologies.GetPlayerResearch;

/// <summary>
/// One technology the Player has finished, and when.
/// </summary>
public interface IDiscoveredTechnology
{
    int TechnologyId { get; }

    string DisplayName { get; }

    /// <summary>
    /// The Round it was discovered in. Zero where it was granted at game setup.
    /// </summary>
    int DiscoveredOnRound { get; }
}
