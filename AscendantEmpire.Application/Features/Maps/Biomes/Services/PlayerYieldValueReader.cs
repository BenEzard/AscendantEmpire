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
        // Only the yield columns are needed off each biome. A projection, so nothing is tracked.
        List<BiomeBaseValues> biomes = await context.CampaignBiomes
            .Select(biome => new BiomeBaseValues
            {
                BiomeType = biome.BiomeTypeId,
                BaseForageValue = biome.BaseForageValue,
                BaseHuntValue = biome.BaseHuntValue,
                BaseFishValue = biome.BaseFishValue,
                BaseRiverFishValue = biome.BaseRiverFishValue,
                BaseFodderValue = biome.BaseFodderValue,
                BaseWoodValue = biome.BaseWoodValue,
                BaseStoneValue = biome.BaseStoneValue,
                BaseBoneValue = biome.BaseBoneValue
            })
            .ToListAsync(cancelToken);

        // Summed in the database, one total per resource and biome across every source granting it.
        List<YieldModifier> totals = await context.PlayerYieldModifiers
            .Where(modifier => modifier.PlayerId == playerId)
            .GroupBy(modifier => new { modifier.Resource, modifier.BiomeTypeId })
            .Select(group => new YieldModifier(
                group.Key.Resource,
                group.Key.BiomeTypeId,
                group.Sum(modifier => modifier.FlatValue),
                group.Sum(modifier => modifier.PercentValue)))
            .ToListAsync(cancelToken);

        Dictionary<(BiomeType Biome, TileResource Resource), ScaledAmount?> baseValues = biomes
            .SelectMany(_ => _TILE_RESOURCES, (biome, resource) => (Biome: biome, Resource: resource))
            .ToDictionary(
                pair => (pair.Biome.BiomeType, pair.Resource),
                pair => pair.Biome.GetBaseValue(pair.Resource) is long baseRawValue ? ScaledAmount.FromRaw(baseRawValue) : (ScaledAmount?)null);

        return PlayerYieldValues.FromModifiers(playerId, baseValues, totals);
    }

    /// <summary>
    /// A biome's base yields, each stored scaled by <c>ScaledAmount.Scale</c>, or <see langword="null"/> where the biome does not have that resource.
    /// </summary>
    private sealed class BiomeBaseValues
    {
        public BiomeType BiomeType { get; init; }
        public long? BaseForageValue { get; init; }
        public long? BaseHuntValue { get; init; }
        public long? BaseFishValue { get; init; }
        public long? BaseRiverFishValue { get; init; }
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
                TileResource.RiverFish => BaseRiverFishValue,
                TileResource.Fodder => BaseFodderValue,
                TileResource.Wood => BaseWoodValue,
                TileResource.Stone => BaseStoneValue,
                TileResource.Bone => BaseBoneValue,
                _ => throw new ArgumentOutOfRangeException(nameof(resource), resource, "Not a tile resource.")
            };
        }
    }
}
