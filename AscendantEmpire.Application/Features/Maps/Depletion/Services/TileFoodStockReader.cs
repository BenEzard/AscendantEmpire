using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.Depletion.Services;

/// <inheritdoc cref="ITileFoodStockReader" />
internal sealed class TileFoodStockReader : ITileFoodStockReader
{
    public async Task<IReadOnlyDictionary<int, IReadOnlyCollection<TileMapResourceStock>>> GetStocksAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<int> tileIds,
        CancellationToken cancelToken = default)
    {
        int[] distinctTileIds = [.. tileIds.Distinct()];

        if (distinctTileIds.Length == 0)
        {
            return new Dictionary<int, IReadOnlyCollection<TileMapResourceStock>>();
        }

        // An instance has no navigation to its type, so the type and its yields are joined rather than projected through one. An instance whose type yields
        // nothing drops out, which is what an inner join should do here: there is no Asset to eat.
        var rows = await context.MapResourceInstances
            .Where(instance => instance.GameId == gameId)
            .Where(instance => distinctTileIds.Contains(instance.CampaignMapId))
            .Join(
                context.MapResourceTypes,
                instance => instance.MapResourceTypeId,
                type => type.Id,
                (instance, type) => new { Instance = instance, type.RequiresResearchToExtract })
            .Join(
                context.MapResourceTypeYields,
                row => row.Instance.MapResourceTypeId,
                yield => yield.MapResourceTypeId,
                (row, yield) => new
                {
                    row.Instance.CampaignMapId,
                    InstanceId = row.Instance.Id,
                    row.Instance.MapResourceTypeId,
                    row.Instance.Quantity,
                    row.RequiresResearchToExtract,
                    yield.AssetId,
                    yield.AmountPerUnit,
                    yield.IsEnabledByDefault
                })
            .ToListAsync(cancelToken);

        if (rows.Count == 0)
        {
            return new Dictionary<int, IReadOnlyCollection<TileMapResourceStock>>();
        }

        IReadOnlyDictionary<(int TypeId, int AssetId), bool> switchesByYield = await MapResourceYieldSwitches.ReadAsync(context, gameId, playerId, cancelToken);

        MapResourceAvailability availability = await MapResourceAvailability.ReadAsync(context, gameId, playerId, cancelToken);

        HashSet<int> researchedTypeIds = rows.Any(row => row.RequiresResearchToExtract)
            ? await MapResourceResearch.ReadResearchedTypeIdsAsync(context, gameId, playerId, cancelToken)
            : [];

        return rows
            .Where(row => availability.UnavailableTypeIds.Contains(row.MapResourceTypeId) == false)
            .Where(row => availability.ObsoleteAssetIds.Contains(row.AssetId) == false)
            .Where(row => row.RequiresResearchToExtract == false || researchedTypeIds.Contains(row.MapResourceTypeId))
            .GroupBy(row => row.CampaignMapId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyCollection<TileMapResourceStock>)
                [
                    .. group.Select(row => new TileMapResourceStock(
                        row.InstanceId,
                        row.AssetId,
                        ToAssetAmount(row.Quantity, row.AmountPerUnit),
                        switchesByYield.TryGetValue((row.MapResourceTypeId, row.AssetId), out bool isEnabled) ? isEnabled : row.IsEnabledByDefault))
                ]);
    }

    /// <summary>
    /// How much of the Asset an instance's quantity amounts to, or <see langword="null"/> when it holds its amount in child rows instead.
    /// </summary>
    private static ScaledAmount? ToAssetAmount(long? quantity, long amountPerUnit)
    {
        return quantity is null ? null : PatchFoodQuantity.ToAssetAmount(quantity.Value, amountPerUnit);
    }
}
