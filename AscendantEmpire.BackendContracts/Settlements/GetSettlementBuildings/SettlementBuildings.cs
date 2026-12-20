using AscendantEmpire.FrontendContracts.Settlements.GetSettlementBuildings;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementBuildings;

/// <inheritdoc cref="ISettlementBuildings" />
public record SettlementBuildings : ISettlementBuildings
{
    public required int SettlementId { get; init; }
    public required int MaxFootprint { get; init; }
    public required int CurrentFootprint { get; init; }
    public required IReadOnlyCollection<ISettlementBuildingType> Buildings { get; init; }
}
