using AscendantEmpire.FrontendContracts.Settlements.GetSettlementBuildings;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementBuildings;

/// <inheritdoc cref="ISettlementBuildingType" />
public record SettlementBuildingType : ISettlementBuildingType
{
    public required int BuildingId { get; init; }
    public required string Name { get; init; }
    public required string? Description { get; init; }
    public required string ImagePath { get; init; }
    public required int Footprint { get; init; }
    public required decimal MaxBuildPoints { get; init; }
    public required decimal MaxHitPoints { get; init; }
    public required bool DoesAnUpgradeExist { get; init; }
    public required int NumberInSettlement { get; init; }
    public required int? MaxNumberInSettlement { get; init; }
    public required int NumberInGame { get; init; }
    public required int? MaxNumberInGame { get; init; }
    public required IReadOnlyCollection<ISettlementBuildingInstance> Instances { get; init; }
}
