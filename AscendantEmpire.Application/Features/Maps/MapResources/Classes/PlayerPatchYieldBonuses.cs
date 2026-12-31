using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Classes;

/// <summary>
/// One bonus to the most a harvest of a MapResourceType can give.
/// </summary>
/// <param name="Biome">The Biome it applies on, or <see langword="null"/> for every Biome.</param>
/// <param name="Geography">The Geography it applies on, or <see langword="null"/> for every Geography.</param>
/// <param name="MaximumBonus">Percentage points, scaled by <c>ScaledPercent.Scale</c>.</param>
internal sealed record PatchYieldBonus(int MapResourceTypeId, BiomeType? Biome, CampaignMapGeographyType? Geography, long MaximumBonus);

/// <summary>
/// The most one Player's harvests can give above the normal yield, as read by <c>IPlayerPatchYieldBonusReader</c>.
/// </summary>
/// <remarks>A snapshot: it does not change if the Player's modifiers do after it was read.</remarks>
internal sealed class PlayerPatchYieldBonuses(IReadOnlyCollection<PatchYieldBonus> bonuses)
{
    /// <summary>
    /// The sum of every bonus covering a patch of the type on this terrain. 0 where there is none, and never less.
    /// </summary>
    public ScaledPercent GetMaximumBonus(int mapResourceTypeId, BiomeType biome, CampaignMapGeographyType geography)
    {
        long total = bonuses
            .Where(bonus => bonus.MapResourceTypeId == mapResourceTypeId)
            .Where(bonus => bonus.Biome is null || bonus.Biome == biome)
            .Where(bonus => bonus.Geography is null || bonus.Geography == geography)
            .Sum(bonus => bonus.MaximumBonus);

        return ScaledPercent.FromRaw(Math.Max(0, total));
    }
}
