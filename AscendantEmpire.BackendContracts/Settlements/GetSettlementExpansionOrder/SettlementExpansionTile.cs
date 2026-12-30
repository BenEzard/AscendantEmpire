using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementExpansionOrder;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementExpansionOrder;

/// <inheritdoc cref="ISettlementExpansionTile" />
public record SettlementExpansionTile : ISettlementExpansionTile
{
    public int X { get; init; }
    public int Y { get; init; }
    public int? Order { get; init; }
    public SettlementExpansionStatus Status { get; init; }
    public SettlementTileSelection Selection { get; init; }
}
