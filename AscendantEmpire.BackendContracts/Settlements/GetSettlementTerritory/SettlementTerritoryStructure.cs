using AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementTerritory;

/// <inheritdoc cref="ISettlementTerritoryStructure" />
public record SettlementTerritoryStructure : ISettlementTerritoryStructure
{
    public required string StructureCode { get; init; }
    public string? SettlementName { get; init; }
    public double CompletionPercent { get; init; }
}
