namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementPopulation;

/// <summary>
/// The new people a Settlement gained at the end of one Round.
/// </summary>
public interface ISettlementPopulationRound
{
    int RoundNumber { get; }

    /// <summary>The people born there.</summary>
    int Births { get; }

    /// <summary>The people who joined from outside.</summary>
    int Arrivals { get; }
}
