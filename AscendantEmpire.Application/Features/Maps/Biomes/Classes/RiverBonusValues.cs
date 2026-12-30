using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Classes;

/// <summary>
/// What each river edge is worth to a land tile in every biome, as <see cref="RiverSustenanceBonus"/> applies it. The Fish an edge adds is the biome's own value.
/// </summary>
/// <param name="PercentPerEdge">What each edge adds to Forage, Hunt and Fodder, whatever the river's width.</param>
internal sealed record RiverBonusValues(ScaledPercent PercentPerEdge)
{
    /// <summary>The figures the game plays with.</summary>
    public static RiverBonusValues Default { get; } = new(ScaledPercent.FromWholePercent(20));
}
