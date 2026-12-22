using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.BackendContracts.Domestic.GetEdicts;

/// <summary>
/// The calling player's edicts, for the Domestic Advisor's Edicts page.
/// </summary>
public record GetEdictsResult
{
    /// <summary>The ration every one of the player's Forces is fed.</summary>
    public required Ration ForceRation { get; init; }

    /// <summary>Civilians first, then each subjugated status and nationality the player holds in a Settlement, by status then nationality.</summary>
    public required IReadOnlyCollection<PopulationRationView> Populations { get; init; }
}
