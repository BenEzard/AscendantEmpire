using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Classes;

/// <summary>
/// One Player's yield of every tile resource, food and materials, for every biome, as read by <c>IPlayerYieldValueReader</c>.
/// </summary>
/// <remarks>
/// A snapshot: it does not change if the Player's modifiers do after it was read. River bonuses are not included; a food caller adds them per tile.
/// </remarks>
internal sealed class PlayerYieldValues(int playerId, IReadOnlyDictionary<(BiomeType Biome, TileResource Resource), ScaledAmount?> values)
{
    /// <summary>
    /// The Player these values belong to.
    /// </summary>
    public int PlayerId { get; } = playerId;

    /// <summary>
    /// The yields once every modifier for a resource, in its biome or in every biome, is summed and applied to the base.
    /// </summary>
    /// <param name="baseValues">Each biome's base yield of each resource, <see langword="null"/> where the biome does not have it.</param>
    public static PlayerYieldValues FromModifiers(
        int playerId,
        IReadOnlyDictionary<(BiomeType Biome, TileResource Resource), ScaledAmount?> baseValues,
        IReadOnlyCollection<YieldModifier> modifiers)
    {
        return new PlayerYieldValues(playerId, baseValues.ToDictionary(
            entry => entry.Key,
            entry =>
            {
                YieldModifier[] applicable =
                [
                    .. modifiers.Where(modifier => modifier.Resource == entry.Key.Resource && (modifier.Biome is null || modifier.Biome == entry.Key.Biome))
                ];

                return YieldValueCalculator.CalculateEffectiveValue(
                    entry.Value,
                    ScaledAmount.FromRaw(applicable.Sum(modifier => modifier.FlatValue)),
                    ScaledPercent.FromRaw(applicable.Sum(modifier => modifier.PercentValue)));
            }));
    }

    /// <summary>
    /// The Player's yield of one resource in one biome.
    /// </summary>
    /// <returns>
    /// The yield (never negative), or <see langword="null"/> when the resource does not exist in that biome - including a biome with no <c>CampaignBiome</c> row at all.
    /// </returns>
    public ScaledAmount? GetValue(BiomeType biome, TileResource resource)
    {
        return values.TryGetValue((biome, resource), out ScaledAmount? value) ? value : null;
    }

    /// <inheritdoc cref="GetValue(BiomeType, TileResource)"/>
    public ScaledAmount? GetValue(BiomeType biome, SustenanceResource resource)
    {
        return GetValue(biome, (TileResource)resource);
    }

    /// <inheritdoc cref="GetValue(BiomeType, TileResource)"/>
    public ScaledAmount? GetValue(BiomeType biome, MaterialResource resource)
    {
        return GetValue(biome, (TileResource)resource);
    }
}
