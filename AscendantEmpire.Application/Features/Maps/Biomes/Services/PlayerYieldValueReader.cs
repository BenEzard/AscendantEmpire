using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Services;

/// <inheritdoc cref="IPlayerYieldValueReader" />
internal sealed class PlayerYieldValueReader : IPlayerYieldValueReader
{
    /// <summary>
    /// Every tile resource, in declaration order.
    /// </summary>
    private static readonly TileResource[] _TILE_RESOURCES = Enum.GetValues<TileResource>();

    public async Task<PlayerYieldValues> GetValuesAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default)
    {
        // Only the seven yield columns are needed off each biome. A projection, so nothing is tracked.
        List<BiomeBaseValues> biomes = await context.CampaignBiomes
            .Select(biome => new BiomeBaseValues
            {
                BiomeType = biome.BiomeTypeId,
                BaseForageValue = biome.BaseForageValue,
                BaseHuntValue = biome.BaseHuntValue,
                BaseFishValue = biome.BaseFishValue,
                BaseFodderValue = biome.BaseFodderValue,
                BaseWoodValue = biome.BaseWoodValue,
                BaseStoneValue = biome.BaseStoneValue,
                BaseBoneValue = biome.BaseBoneValue
            })
            .ToListAsync(cancelToken);

        // One total per resource and biome, summed across every source granting it. A null biome is the "every biome" total, which counts towards each biome.
        Dictionary<(TileResource Resource, BiomeType? Biome), ModifierTotals> totals = await context.PlayerYieldModifiers
            .Where(modifier => modifier.PlayerId == playerId)
            .GroupBy(modifier => new { modifier.Resource, modifier.BiomeTypeId })
            .Select(group => new
            {
                group.Key.Resource,
                group.Key.BiomeTypeId,
                FlatValue = group.Sum(modifier => modifier.FlatValue),
                PercentValue = group.Sum(modifier => modifier.PercentValue)
            })
            .ToDictionaryAsync(group => (group.Resource, group.BiomeTypeId), group => new ModifierTotals(group.FlatValue, group.PercentValue), cancelToken);

        Dictionary<(BiomeType Biome, TileResource Resource), ScaledAmount?> values = biomes
            .SelectMany(_ => _TILE_RESOURCES, (biome, resource) => (Biome: biome, Resource: resource))
            .ToDictionary(pair => (pair.Biome.BiomeType, pair.Resource), pair => CalculateValue(pair.Biome, pair.Resource, totals));

        return new PlayerYieldValues(playerId, values);
    }

    /// <summary>
    /// One biome's effective yield of one resource: its base with the biome's own modifier totals and the every-biome totals applied.
    /// </summary>
    private static ScaledAmount? CalculateValue(BiomeBaseValues biome, TileResource resource, Dictionary<(TileResource Resource, BiomeType? Biome), ModifierTotals> totals)
    {
        ModifierTotals biomeTotals = totals.GetValueOrDefault((resource, biome.BiomeType));
        ModifierTotals everyBiomeTotals = totals.GetValueOrDefault((resource, null));

        long? baseRawValue = biome.GetBaseValue(resource);
        ScaledAmount? baseValue = baseRawValue is null ? null : ScaledAmount.FromRaw(baseRawValue.Value);

        long flatRawTotal = checked(biomeTotals.FlatValue + everyBiomeTotals.FlatValue);
        long percentRawTotal = checked(biomeTotals.PercentValue + everyBiomeTotals.PercentValue);

        return YieldValueCalculator.CalculateEffectiveValue(baseValue, ScaledAmount.FromRaw(flatRawTotal), ScaledPercent.FromRaw(percentRawTotal));
    }

    /// <summary>
    /// A biome's seven base yields, each stored scaled by <c>ScaledAmount.Scale</c>, or <see langword="null"/> where the biome does not have that resource.
    /// </summary>
    private sealed class BiomeBaseValues
    {
        public BiomeType BiomeType { get; init; }
        public long? BaseForageValue { get; init; }
        public long? BaseHuntValue { get; init; }
        public long? BaseFishValue { get; init; }
        public long? BaseFodderValue { get; init; }
        public long? BaseWoodValue { get; init; }
        public long? BaseStoneValue { get; init; }
        public long? BaseBoneValue { get; init; }

        /// <summary>
        /// The base value column that holds the given resource.
        /// </summary>
        public long? GetBaseValue(TileResource resource)
        {
            return resource switch
            {
                TileResource.Forage => BaseForageValue,
                TileResource.Hunt => BaseHuntValue,
                TileResource.Fish => BaseFishValue,
                TileResource.Fodder => BaseFodderValue,
                TileResource.Wood => BaseWoodValue,
                TileResource.Stone => BaseStoneValue,
                TileResource.Bone => BaseBoneValue,
                _ => throw new ArgumentOutOfRangeException(nameof(resource), resource, "Not a tile resource.")
            };
        }
    }

    /// <summary>
    /// The summed flat and percent parts of the modifiers for one resource and biome, each stored scaled; zero where there are none.
    /// </summary>
    private readonly record struct ModifierTotals(long FlatValue, long PercentValue);
}
