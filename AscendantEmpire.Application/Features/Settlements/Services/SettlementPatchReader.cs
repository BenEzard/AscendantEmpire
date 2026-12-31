using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Settlements.Services;

/// <inheritdoc cref="ISettlementPatchReader" />
internal sealed class SettlementPatchReader(
    IMapResourceRegenerationReader regenerationReader,
    IPlayerPatchYieldBonusReader yieldBonusReader,
    ILogger<SettlementPatchReader> logger) : ISettlementPatchReader
{
    public async Task<IReadOnlyDictionary<int, IReadOnlyList<SettlementPatch>>> GetPatchesAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<PatchTile> tiles,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tiles);

        Dictionary<int, PatchTile> tileById = tiles.DistinctBy(tile => tile.CampaignMapId).ToDictionary(tile => tile.CampaignMapId);

        if (tileById.Count == 0)
        {
            return new Dictionary<int, IReadOnlyList<SettlementPatch>>();
        }

        int[] tileIds = [.. tileById.Keys];
        var workedMethods = ExtractionRateCalculator.BASE_STRIP_RATES.Keys.ToList();

        // Discovered by this Player, renewable and worked by a Settlement. An instance has no navigation to its type, so the type is joined.
        var instances = await context.MapResourceInstances
            .AsNoTracking()
            .Where(instance => instance.GameId == gameId)
            .Where(instance => tileIds.Contains(instance.CampaignMapId))
            .Where(instance => context.PlayerKnownMapResources.Any(known => known.GameId == gameId && known.PlayerId == playerId && known.MapResourceInstanceId == instance.Id))
            .Join(context.MapResourceTypes, instance => instance.MapResourceTypeId, type => type.Id, (instance, type) => new { Instance = instance, Type = type })
            .Where(row => row.Type.IsRenewable && workedMethods.Contains(row.Type.ExtractionMethod))
            .Select(row => new
            {
                row.Instance.Id,
                row.Instance.CampaignMapId,
                row.Instance.MapResourceTypeId,
                row.Instance.Slot,
                row.Instance.Quantity,
                row.Instance.FirstWorkedQuantity,
                row.Type.IsDistribution,
                row.Type.ExtractionMethod,
                row.Type.RequiresResearchToExtract
            })
            .ToListAsync(cancelToken);

        if (instances.Count == 0)
        {
            return new Dictionary<int, IReadOnlyList<SettlementPatch>>();
        }

        int[] typeIds = [.. instances.Select(instance => instance.MapResourceTypeId).Distinct()];
        int[] distributionIds = [.. instances.Where(instance => instance.IsDistribution).Select(instance => instance.Id)];

        HashSet<int> researchedTypeIds = await ReadResearchedTypeIdsAsync(context, gameId, playerId, [.. instances.Where(instance => instance.RequiresResearchToExtract).Select(instance => instance.MapResourceTypeId).Distinct()], cancelToken);

        var yieldsByTypeId = (await context.MapResourceTypeYields
            .AsNoTracking()
            .Where(yield => typeIds.Contains(yield.MapResourceTypeId))
            .Join(context.Assets, yield => yield.AssetId, asset => asset.Id, (yield, asset) => new { yield.MapResourceTypeId, yield.AssetId, yield.AmountPerUnit, yield.IsEnabledByDefault, asset.StorageScope })
            .ToListAsync(cancelToken))
            .ToLookup(yield => yield.MapResourceTypeId);

        ILookup<int, DistributedQuantity> amountsByInstanceId = distributionIds.Length == 0
            ? Array.Empty<(int, DistributedQuantity)>().ToLookup(entry => entry.Item1, entry => entry.Item2)
            : (await context.MapResourceInstanceAmounts
                .AsNoTracking()
                .Where(amount => distributionIds.Contains(amount.MapResourceInstanceId))
                // An Asset no bank holds would fail the Settlement's whole credit, so it stays on the tile.
                .Join(context.Assets.Where(asset => asset.StorageScope == AssetStorageScope.SettlementBank), amount => amount.AssetId, asset => asset.Id, (amount, asset) => amount)
                .Select(amount => new { amount.MapResourceInstanceId, amount.AssetId, amount.Amount })
                .ToListAsync(cancelToken))
                .ToLookup(amount => amount.MapResourceInstanceId, amount => new DistributedQuantity { AssetId = amount.AssetId, Amount = amount.Amount });

        IReadOnlyDictionary<(int TypeId, int AssetId), bool> switchesByYield = await MapResourceYieldSwitches.ReadAsync(context, gameId, playerId, cancelToken);

        PlayerPatchYieldBonuses yieldBonuses = await yieldBonusReader.GetBonusesAsync(context, playerId, cancelToken);

        Dictionary<int, Dictionary<HabitatScope, RenewableHabitat>> habitatsByType = (await regenerationReader.GetRenewableHabitatConfigAsync(context, cancelToken))
            .Where(habitat => typeIds.Contains(habitat.MapResourceTypeId))
            .GroupBy(habitat => habitat.MapResourceTypeId)
            .ToDictionary(group => group.Key, group => group.ToDictionary(habitat => new HabitatScope(habitat.BiomeTypeId, habitat.CampaignMapGeographyTypeId)));

        var patchesByTileId = new Dictionary<int, List<SettlementPatch>>();

        foreach (var instance in instances)
        {
            if (instance.RequiresResearchToExtract && researchedTypeIds.Contains(instance.MapResourceTypeId) == false)
            {
                continue;
            }

            PatchTile tile = tileById[instance.CampaignMapId];

            // A tile repainted out of its type's habitat: regeneration skips it too, so there is no growth to measure a take against.
            RenewableHabitat? habitat = MapResourceRegenerationRules.FindHabitat(habitatsByType, instance.MapResourceTypeId, tile.BiomeTypeId, tile.GeographyTypeId);

            if (habitat is null)
            {
                logger.LogWarning(
                    "MapResource instance Id {MapResourceInstanceId} of type Id {MapResourceTypeId} on tile Id {CampaignMapId} in Game Id {GameId} has no habitat for its tile, so no Settlement harvested it.",
                    instance.Id,
                    instance.MapResourceTypeId,
                    instance.CampaignMapId,
                    gameId);

                continue;
            }

            DistributedQuantity[] amounts = instance.IsDistribution ? [.. amountsByInstanceId[instance.Id].Where(amount => amount.Amount > 0)] : [];
            long quantity = instance.IsDistribution ? amounts.Sum(amount => amount.Amount) : instance.Quantity ?? 0;

            if (quantity <= 0)
            {
                continue;
            }

            SettlementPatchYield[] yields = instance.IsDistribution
                ? []
                : [
                    .. yieldsByTypeId[instance.MapResourceTypeId]
                        .Where(yield => yield.AmountPerUnit > 0 && yield.StorageScope == AssetStorageScope.SettlementBank)
                        .Where(yield => switchesByYield.TryGetValue((yield.MapResourceTypeId, yield.AssetId), out bool switched) ? switched : yield.IsEnabledByDefault)
                        .OrderBy(yield => yield.AssetId)
                        .Select(yield => new SettlementPatchYield(yield.AssetId, yield.AmountPerUnit))
                ];

            // Stripping a patch that gives the owner nothing would empty the tile for nothing.
            if (instance.IsDistribution == false && yields.Length == 0)
            {
                continue;
            }

            if (patchesByTileId.TryGetValue(instance.CampaignMapId, out List<SettlementPatch>? onTile) == false)
            {
                onTile = [];
                patchesByTileId[instance.CampaignMapId] = onTile;
            }

            onTile.Add(new SettlementPatch(
                instance.Id,
                instance.MapResourceTypeId,
                instance.Slot,
                instance.ExtractionMethod,
                instance.IsDistribution,
                quantity,
                amounts,
                yields,
                instance.FirstWorkedQuantity ?? quantity,
                habitat.GrowthPercentage)
            {
                MaximumYieldBonus = yieldBonuses.GetMaximumBonus(instance.MapResourceTypeId, tile.BiomeTypeId, tile.GeographyTypeId)
            });
        }

        return patchesByTileId.ToDictionary(
            entry => entry.Key,
            entry => (IReadOnlyList<SettlementPatch>)[.. entry.Value.OrderBy(patch => patch.Slot).ThenBy(patch => patch.MapResourceInstanceId)]);
    }

    private static async Task<HashSet<int>> ReadResearchedTypeIdsAsync(AscendantEmpireContext context, int gameId, int playerId, int[] gatedTypeIds, CancellationToken cancelToken)
    {
        if (gatedTypeIds.Length == 0)
        {
            return [];
        }

        return [.. await context.PlayerMapResourceTypeKnowledge
            .Where(knowledge => knowledge.GameId == gameId && knowledge.PlayerId == playerId)
            .Where(knowledge => gatedTypeIds.Contains(knowledge.MapResourceTypeId))
            .Where(knowledge => knowledge.ResearchedOnRound != null)
            .Select(knowledge => knowledge.MapResourceTypeId)
            .ToListAsync(cancelToken)];
    }
}
