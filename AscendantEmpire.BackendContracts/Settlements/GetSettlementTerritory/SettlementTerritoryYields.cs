using AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementTerritory;

/// <inheritdoc cref="ISettlementTerritoryYields" />
public record SettlementTerritoryYields : ISettlementTerritoryYields
{
    public decimal? Forage { get; init; }
    public decimal? Hunt { get; init; }
    public decimal? Fish { get; init; }
    public decimal? Fodder { get; init; }
    public decimal? Wood { get; init; }
    public decimal? Stone { get; init; }
    public decimal? Bone { get; init; }
    public bool IsEstimated { get; init; }
}
