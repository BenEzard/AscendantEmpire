using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementAssetInputs;

/// <summary>
/// How much of one Asset a Settlement's harvest put into store, Round by Round.
/// </summary>
public interface ISettlementAssetInput
{
    int AssetId { get; }

    string DisplayName { get; }

    /// <summary>Root-relative URL of the Asset's icon. Empty when the catalogue has none.</summary>
    string IconPath { get; }

    AssetGrade AssetGrade { get; }

    /// <summary>
    /// The whole amount stored in each of <see cref="ISettlementAssetInputs.RoundNumbers"/>, in the same order. What was lost for want of storage is left out.
    /// </summary>
    IReadOnlyList<long> Quantities { get; }
}
