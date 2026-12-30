using AscendantEmpire.FrontendContracts.Settlements.GetSettlementExpansionOrder;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementExpansionOrder;

/// <inheritdoc cref="ISettlementExpansionOrder" />
public record SettlementExpansionOrder : ISettlementExpansionOrder
{
    public int SettlementId { get; init; }
    public long SpareWorkers { get; init; }
    public required IReadOnlyCollection<ISettlementExpansionTile> Tiles { get; init; }
}
