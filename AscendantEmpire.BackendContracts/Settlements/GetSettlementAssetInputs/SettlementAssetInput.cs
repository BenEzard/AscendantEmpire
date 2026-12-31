using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementAssetInputs;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementAssetInputs;

/// <inheritdoc cref="ISettlementAssetInput" />
public record SettlementAssetInput : ISettlementAssetInput
{
    public required int AssetId { get; init; }
    public required string DisplayName { get; init; }
    public required string IconPath { get; init; }
    public required AssetGrade AssetGrade { get; init; }
    public required IReadOnlyList<long> Quantities { get; init; }
}
