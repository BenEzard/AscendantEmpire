using AscendantEmpire.FrontendContracts.Settlements.GetSettlementBuildings;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementBuildings;

/// <inheritdoc cref="ISettlementBuildingInstance" />
public record SettlementBuildingInstance : ISettlementBuildingInstance
{
    public required int Id { get; init; }
    public required decimal CurrentBuildPoints { get; init; }
    public required decimal CurrentHitPoints { get; init; }
    public required bool IsAtMaxBuildPoints { get; init; }
    public required bool IsAtMaxHealth { get; init; }
}
