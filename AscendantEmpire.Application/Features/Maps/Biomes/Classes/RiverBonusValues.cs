using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Classes;

/// <summary>
/// What each river edge is worth to a land tile, as <see cref="RiverSustenanceBonus"/> applies it.
/// </summary>
/// <param name="PercentPerEdge">What each edge adds to Forage, Hunt and Fodder, whatever the river's width.</param>
/// <param name="MediumRiverFish">The flat Fish a single Medium edge adds.</param>
/// <param name="LargeRiverFish">The flat Fish a single Large edge adds.</param>
internal sealed record RiverBonusValues(ScaledPercent PercentPerEdge, ScaledAmount MediumRiverFish, ScaledAmount LargeRiverFish)
{
    /// <summary>The figures the game plays with.</summary>
    public static RiverBonusValues Default { get; } = new(
        PercentPerEdge: ScaledPercent.FromWholePercent(20),
        MediumRiverFish: ScaledAmount.FromWhole(15),
        LargeRiverFish: ScaledAmount.FromWhole(30));
}
