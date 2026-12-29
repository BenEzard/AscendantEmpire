namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementPopulation;

/// <summary>
/// How a Settlement's population has grown lately, for the Settlement Manager's Population page.
/// </summary>
public interface ISettlementPopulation
{
    int SettlementId { get; }

    /// <summary>The latest recorded Rounds, newest first. Empty until the Settlement's first meal.</summary>
    IReadOnlyCollection<ISettlementPopulationRound> Rounds { get; }
}
