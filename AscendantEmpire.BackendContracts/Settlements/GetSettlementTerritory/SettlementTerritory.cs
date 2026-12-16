using AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementTerritory;

/// <inheritdoc cref="ISettlementTerritory" />
public record SettlementTerritory : ISettlementTerritory
{
    public int SettlementId { get; init; }
    public int OriginX { get; init; }
    public int OriginY { get; init; }
    public required IReadOnlyCollection<ISettlementTerritoryTile> Tiles { get; init; }
}
