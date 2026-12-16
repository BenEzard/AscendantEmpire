using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Games;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.TileAssets.Services;

/// <inheritdoc cref="ITileAssetDropService" />
/// <remarks>
/// <para>
/// <b>Banked</b> only in the dropper's own finished, standing Settlement. Someone else's territory is not their store, and an unfinished Settlement has none.
/// A credit the bank service refuses is not a refusal of the drop: the whole amount is passed on and lies on the ground instead.
/// </para>
/// <para>
/// <b>Returned</b> only to a MapResource yielding nothing but the dropped Asset. Adding units to a patch with several yields would create its other yields
/// out of nothing. The conversion back to the patch's units is rounded down, which loses at most a thousandth of a unit.
/// </para>
/// <para>
/// <b>Piled</b> in whole units, the fraction discarded, so a tile never holds a pile too small to see or pick up.
/// </para>
/// </remarks>
internal sealed class TileAssetDropService(
    ILogger<TileAssetDropService> logger,
    IAssetBankCreditService creditService) : ITileAssetDropService
{
    public async Task<ServiceResult<TileAssetDropOutcome>> DropAsync(AscendantEmpireContext context, TileAssetDrop drop, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(drop);

        Dictionary<int, long> leftByAssetId = drop.DroppedRawByAssetId
            .Where(entry => entry.Value > 0)
            .ToDictionary(entry => entry.Key, entry => entry.Value);

        Dictionary<int, long> banked = await BankAsync(context, drop, leftByAssetId, cancelToken);
        Dictionary<int, long> returned = await ReturnAsync(context, drop, leftByAssetId, cancelToken);
        Dictionary<int, long> piled = await PileAsync(context, drop, leftByAssetId, cancelToken);

        return ServiceResult<TileAssetDropOutcome>.Succeed(new TileAssetDropOutcome(banked, returned, piled));
    }

    public async Task<bool> BanksIntoSettlementAsync(AscendantEmpireContext context, int gameId, int playerId, int? settlementId, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (settlementId is not int id)
        {
            return false;
        }

        return await context.Settlements
            .WhereComplete()
            .AnyAsync(settlement => settlement.Id == id
                && settlement.GameId == gameId
                && settlement.StructureInstance.RemovedOnTurnId == null
                && settlement.StructureInstance.OwnedByPlayerId == playerId,
                cancelToken);
    }

    /// <summary>
    /// Credits what it can to the dropper's own Settlement, lowering <paramref name="leftByAssetId"/> by what was placed.
    /// </summary>
    private async Task<Dictionary<int, long>> BankAsync(
        AscendantEmpireContext context,
        TileAssetDrop drop,
        Dictionary<int, long> leftByAssetId,
        CancellationToken cancelToken)
    {
        var banked = new Dictionary<int, long>();

        if (drop.OwnedBySettlementId is not int settlementId || leftByAssetId.Count == 0)
        {
            return banked;
        }

        if (!await BanksIntoSettlementAsync(context, drop.GameId, drop.PlayerId, settlementId, cancelToken))
        {
            return banked;
        }

        AssetCredit[] credits =
        [
            .. leftByAssetId
                .OrderBy(entry => entry.Key)
                .Select(entry => AssetCredit.AtSettlement(drop.PlayerId, settlementId, entry.Key, ScaledAmount.FromRaw(entry.Value)))
        ];

        ServiceResult<IReadOnlyList<AssetCreditPlacement>> creditResult = await creditService.CreditAsync(context, credits, cancelToken);

        if (creditResult.HasSucceeded == false)
        {
            logger.LogWarning(
                "A drop by Player Id {PlayerId} on Campaign Map Tile Id {TileId} could not be banked in Settlement Id {SettlementId}, so it was left on the tile: {Errors}",
                drop.PlayerId, drop.CampaignMapId, settlementId, string.Join("; ", creditResult.Errors));

            return banked;
        }

        foreach (AssetCreditPlacement placement in creditResult.SuccessValue ?? [])
        {
            int assetId = placement.Credit.AssetId;

            banked[assetId] = banked.GetValueOrDefault(assetId) + placement.RawPlaced;
            leftByAssetId[assetId] -= placement.RawPlaced;
        }

        RemoveEmptied(leftByAssetId);

        return banked.Where(entry => entry.Value > 0).ToDictionary();
    }

    /// <summary>
    /// Adds what is left of each Asset back to the first single-yield MapResource on the tile that gives it, taking it out of <paramref name="leftByAssetId"/>.
    /// </summary>
    /// <remarks>
    /// Single-yield by the catalogue, not by the takeable view: that view drops the yields this Player has switched off, and a patch whose other yield is
    /// merely off for them would still give it to anyone else.
    /// </remarks>
    private static async Task<Dictionary<int, long>> ReturnAsync(
        AscendantEmpireContext context,
        TileAssetDrop drop,
        Dictionary<int, long> leftByAssetId,
        CancellationToken cancelToken)
    {
        var returned = new Dictionary<int, long>();

        int[] typeIds = [.. drop.Takeable.Select(resource => resource.MapResourceTypeId).Distinct()];

        HashSet<int> singleYieldTypeIds = [.. await context.MapResourceTypeYields
            .Where(yield => typeIds.Contains(yield.MapResourceTypeId))
            .GroupBy(yield => yield.MapResourceTypeId)
            .Where(type => type.Count() == 1)
            .Select(type => type.Key)
            .ToListAsync(cancelToken)];

        foreach (int assetId in leftByAssetId.Keys.Order().ToList())
        {
            TakeableMapResource? target = drop.Takeable
                .OrderBy(resource => resource.Slot)
                .ThenBy(resource => resource.MapResourceInstanceId)
                .FirstOrDefault(resource => singleYieldTypeIds.Contains(resource.MapResourceTypeId)
                    && resource.Yields.Count == 1
                    && resource.Yields.First().AssetId == assetId
                    && resource.Yields.First().AmountPerUnit > 0);

            if (target is null)
            {
                continue;
            }

            MapResourceInstance? instance = await context.MapResourceInstances
                .SingleOrDefaultAsync(row => row.Id == target.MapResourceInstanceId && row.GameId == drop.GameId, cancelToken);

            if (instance?.Quantity is null)
            {
                continue;
            }

            long amountRaw = leftByAssetId[assetId];
            long unitsRaw = (long)((Int128)amountRaw * ScaledAmount.Scale / target.Yields.First().AmountPerUnit);

            instance.Quantity += unitsRaw;
            returned[assetId] = amountRaw;
            leftByAssetId[assetId] = 0;
        }

        RemoveEmptied(leftByAssetId);

        return returned;
    }

    /// <summary>
    /// Lays what is left of each Asset on the tile in whole units, topping up the pile already there.
    /// </summary>
    private static async Task<Dictionary<int, long>> PileAsync(
        AscendantEmpireContext context,
        TileAssetDrop drop,
        Dictionary<int, long> leftByAssetId,
        CancellationToken cancelToken)
    {
        var piled = new Dictionary<int, long>();

        foreach ((int assetId, long amountRaw) in leftByAssetId.OrderBy(entry => entry.Key))
        {
            long wholeRaw = ScaledAmount.FromRaw(amountRaw).FloorToWhole().RawValue;

            if (wholeRaw <= 0)
            {
                continue;
            }

            TileAsset? pile = await context.TileAssets
                .SingleOrDefaultAsync(row => row.CampaignMapId == drop.CampaignMapId && row.AssetId == assetId, cancelToken);

            if (pile is null)
            {
                context.TileAssets.Add(new TileAsset
                {
                    GameId = drop.GameId,
                    CampaignMapId = drop.CampaignMapId,
                    AssetId = assetId,
                    Quantity = wholeRaw,
                    DroppedOnRound = drop.RoundNumber
                });
            }
            else
            {
                pile.Quantity += wholeRaw;
                pile.DroppedOnRound = drop.RoundNumber;
            }

            piled[assetId] = wholeRaw;
        }

        return piled;
    }

    private static void RemoveEmptied(Dictionary<int, long> leftByAssetId)
    {
        foreach (int assetId in leftByAssetId.Where(entry => entry.Value <= 0).Select(entry => entry.Key).ToList())
        {
            leftByAssetId.Remove(assetId);
        }
    }
}
