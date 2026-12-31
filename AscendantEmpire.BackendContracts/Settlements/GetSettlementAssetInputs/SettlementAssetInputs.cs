using AscendantEmpire.FrontendContracts.Settlements.GetSettlementAssetInputs;

namespace AscendantEmpire.BackendContracts.Settlements.GetSettlementAssetInputs;

/// <inheritdoc cref="ISettlementAssetInputs" />
public record SettlementAssetInputs : ISettlementAssetInputs
{
    public required int SettlementId { get; init; }
    public required IReadOnlyList<int> RoundNumbers { get; init; }
    public required IReadOnlyCollection<ISettlementAssetInput> Assets { get; init; }
}
