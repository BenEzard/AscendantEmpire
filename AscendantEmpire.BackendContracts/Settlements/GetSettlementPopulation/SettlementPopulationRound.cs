using AscendantEmpire.FrontendContracts.Settlements.GetSettlementPopulation;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementPopulation;

/// <inheritdoc cref="ISettlementPopulationRound" />
public record SettlementPopulationRound : ISettlementPopulationRound
{
    public required int RoundNumber { get; init; }
    public required int Births { get; init; }
    public required int Arrivals { get; init; }
}
