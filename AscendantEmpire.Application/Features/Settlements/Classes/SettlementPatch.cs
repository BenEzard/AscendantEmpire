using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// One territory tile a Settlement's patches are read for, with the terrain that decides which habitat covers each patch.
/// </summary>
internal readonly record struct PatchTile(int CampaignMapId, BiomeType BiomeTypeId, CampaignMapGeographyType GeographyTypeId);

/// <summary>
/// One MapResource patch a Settlement's owner can harvest, with the habitat values its take is measured against.
/// </summary>
/// <remarks>
/// Flat and free of EF, so the harvest's arithmetic stays pure. Only a patch passing Take Resources' gates reaches here: discovered, researched where its type needs
/// it, renewable, worked by a method a Settlement works, and holding something.
/// </remarks>
/// <param name="QuantityRaw">What the patch holds, raw; a Distribution's total across its <paramref name="Amounts"/>.</param>
/// <param name="Amounts">A Distribution's Assets and their amounts; empty for any other kind.</param>
/// <param name="Yields">The yields the owner receives, already filtered by their switches; empty for a Distribution, which gives all its Assets.</param>
/// <param name="FirstWorkedQuantityRaw">What the patch held when a Settlement first worked it, raw, which is what it holds now where none has yet.</param>
/// <param name="GrowthPercentage">The growth of the habitat covering the patch's tile, as a fraction.</param>
internal sealed record SettlementPatch(
    int MapResourceInstanceId,
    int MapResourceTypeId,
    byte Slot,
    ExtractionMethod ExtractionMethod,
    bool IsDistribution,
    long QuantityRaw,
    IReadOnlyCollection<DistributedQuantity> Amounts,
    IReadOnlyCollection<SettlementPatchYield> Yields,
    long FirstWorkedQuantityRaw,
    decimal GrowthPercentage)
{
    /// <summary>
    /// The most the owner's harvest can give above the normal yield. Not read for a Distribution.
    /// </summary>
    public ScaledPercent MaximumYieldBonus { get; init; }
}

/// <summary>
/// One Asset a single-quantity patch gives its owner, at its type's rate per unit, raw.
/// </summary>
internal sealed record SettlementPatchYield(int AssetId, long AmountPerUnit);
