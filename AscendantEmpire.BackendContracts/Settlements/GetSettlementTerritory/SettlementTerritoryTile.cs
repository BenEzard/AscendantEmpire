using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.CampaignMaps;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementTerritory;

/// <inheritdoc cref="ISettlementTerritoryTile" />
public record SettlementTerritoryTile : ISettlementTerritoryTile
{
    public int X { get; init; }
    public int Y { get; init; }
    public int OffsetX { get; init; }
    public int OffsetY { get; init; }
    public bool IsTerritory { get; init; }
    public bool IsExplored { get; init; }
    public bool IsObserved { get; init; }
    public BiomeType? BiomeTypeId { get; init; }
    public CampaignMapGeographyType? CampaignMapGeographyTypeId { get; init; }
    public ITileRivers? Rivers { get; init; }
    public int? OwnerPlayerId { get; init; }
    public bool IsOccupied { get; init; }
    public IReadOnlyCollection<ISettlementTerritoryStructure> Structures { get; init; } = [];
    public ISettlementTerritoryYields? Yields { get; init; }
}
