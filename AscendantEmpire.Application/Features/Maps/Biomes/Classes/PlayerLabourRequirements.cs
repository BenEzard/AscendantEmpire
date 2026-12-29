using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Classes;

/// <summary>
/// One Player's labour requirement for every biome, as read by <c>IPlayerLabourRequirementReader</c>: the workers needed to fully work one territory tile.
/// </summary>
/// <remarks>A snapshot: it does not change if the Player's modifiers do after it was read.</remarks>
internal sealed class PlayerLabourRequirements(int playerId, IReadOnlyDictionary<BiomeType, int> requirements)
{
    public int PlayerId { get; } = playerId;

    /// <summary>
    /// The requirements once every modifier for a biome, or for every biome, is summed and applied to the base.
    /// </summary>
    public static PlayerLabourRequirements FromModifiers(int playerId, IReadOnlyDictionary<BiomeType, int> baseRequirements, IReadOnlyCollection<LabourModifier> modifiers)
    {
        return new PlayerLabourRequirements(playerId, baseRequirements.ToDictionary(
            entry => entry.Key,
            entry =>
            {
                LabourModifier[] applicable = [.. modifiers.Where(modifier => modifier.Biome is null || modifier.Biome == entry.Key)];

                return LabourRequirementCalculator.CalculateRequirement(
                    entry.Value,
                    ScaledAmount.FromRaw(applicable.Sum(modifier => modifier.FlatValue)),
                    ScaledPercent.FromRaw(applicable.Sum(modifier => modifier.PercentValue)));
            }));
    }

    /// <summary>
    /// The workers the Player needs to fully work a tile of the biome, never below <see cref="LabourRequirementCalculator.MINIMUM_REQUIREMENT"/>.
    /// </summary>
    /// <remarks>A biome with no <c>CampaignBiome</c> row answers the minimum, so a tile is never unworkable for want of catalogue data.</remarks>
    public int GetRequirement(BiomeType biome)
    {
        return requirements.TryGetValue(biome, out int requirement) ? requirement : LabourRequirementCalculator.MINIMUM_REQUIREMENT;
    }
}
