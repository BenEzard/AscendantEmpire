using AscendantEmpire.FrontendContracts.Settlements.GetSettlementPopulation;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementPopulation;

/// <inheritdoc cref="ISettlementPopulation" />
public record SettlementPopulation : ISettlementPopulation
{
    public required int SettlementId { get; init; }
    public required IReadOnlyCollection<ISettlementPopulationRound> Rounds { get; init; }
}
