using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.Assets.GetPlayerAssetHistory;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Assets.Handlers;

/// <summary>
/// Reads how one Player's stock of one Asset has moved over the most recent Rounds.
/// </summary>
/// <param name="RoundCount">The most Rounds to report, the current one included.</param>
public record GetPlayerAssetHistoryRequest(int GameId, int PlayerId, int AssetId, int RoundCount) : IRequest<ServiceResult<PlayerAssetHistory>>;

/// <remarks>
/// Registered and run by <c>ValidationBehaviour</c> before the handler is reached, so the handler does not invoke it itself.
/// </remarks>
internal class GetPlayerAssetHistoryRequestValidator : Validator<GetPlayerAssetHistoryRequest>
{
    public GetPlayerAssetHistoryRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.AssetId)
            .GreaterThan(0).WithMessage("Asset Id is required.");

        RuleFor(x => x.RoundCount)
            .GreaterThan(0).WithMessage("At least one round must be requested.");
    }
}

/// <summary>
/// Lines the per-Round records up into one unbroken run of Rounds.
/// </summary>
/// <remarks>
/// <para>
/// No row means zero, but only from the Round the Game began recording. That is the first Round any of its Players has production for, since the harvest is the first
/// thing a Round records. Earlier Rounds are left out: reporting them as zero would show a jump that never happened.
/// </para>
/// <para>
/// The current Round's total is not stored until it ends, so what is held now stands in for it.
/// </para>
/// </remarks>
internal class GetPlayerAssetHistoryHandler(
    ILogger<GetPlayerAssetHistoryHandler> logger,
    IMediator mediator,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ICampaignTurnService campaignTurnService
) : IRequestHandler<GetPlayerAssetHistoryRequest, ServiceResult<PlayerAssetHistory>>
{
    public async Task<ServiceResult<PlayerAssetHistory>> Handle(GetPlayerAssetHistoryRequest request, CancellationToken cancellationToken)
    {
        // Cheap "is this Player part of this in-progress Game" probe
        ServiceResult<IReadOnlyCollection<GameContext>> gameContextResult = await mediator.Send(new GetGameContextRequest(request.GameId, request.PlayerId), cancellationToken);

        if (gameContextResult.SuccessValue is not { Count: > 0 })
        {
            logger.LogWarning("No in-progress game found for Game Id {GameId} and Player Id {PlayerId}.", request.GameId, request.PlayerId);

            return ServiceResult<PlayerAssetHistory>.NotFound($"No in-progress game found for Game Id: {request.GameId} and Player Id: {request.PlayerId}.");
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancellationToken);

        if (await context.Assets.AnyAsync(asset => asset.Id == request.AssetId, cancellationToken) == false)
        {
            return ServiceResult<PlayerAssetHistory>.NotFound($"No asset found for Asset Id: {request.AssetId}.");
        }

        ServiceResult<int> currentRoundResult = await campaignTurnService.GetCurrentRoundNumberAsync(context, request.GameId, cancellationToken);

        if (currentRoundResult.HasSucceeded == false)
        {
            return new ServiceResult<PlayerAssetHistory>
            {
                StatusCode = currentRoundResult.StatusCode,
                Errors = currentRoundResult.Errors
            };
        }

        int currentRound = currentRoundResult.SuccessValue;

        int firstRecordedRound = await context.PlayerAssetProductions
            .Where(row => row.Player.GameId == request.GameId)
            .MinAsync(row => (int?)row.RoundNumber, cancellationToken) ?? currentRound;

        int firstRound = Math.Max(firstRecordedRound, currentRound - request.RoundCount + 1);

        var history = new PlayerAssetHistory
        {
            AssetId = request.AssetId,
            CurrentRoundNumber = currentRound,
            Rounds = await ReadRoundsAsync(context, request.PlayerId, request.AssetId, firstRound, currentRound, cancellationToken),
            Settlements = await ReadSettlementsAsync(
                context,
                request.PlayerId,
                request.AssetId,
                currentRound,
                lastRoundIsRecorded: firstRecordedRound < currentRound,
                cancellationToken)
        };

        return ServiceResult<PlayerAssetHistory>.Succeed(history);
    }

    private static async Task<IReadOnlyCollection<PlayerAssetHistoryRound>> ReadRoundsAsync(
        AscendantEmpireContext context,
        int playerId,
        int assetId,
        int firstRound,
        int currentRound,
        CancellationToken cancellationToken)
    {
        var productionByRound = await context.PlayerAssetProductions
            .Where(row => row.PlayerId == playerId && row.AssetId == assetId && row.RoundNumber >= firstRound)
            .GroupBy(row => row.RoundNumber)
            .Select(group => new
            {
                RoundNumber = group.Key,
                Produced = group.Sum(row => row.ProducedQuantity),
                Lost = group.Sum(row => row.LostQuantity)
            })
            .ToDictionaryAsync(row => row.RoundNumber, cancellationToken);

        Dictionary<int, long> usedByRound = await context.PlayerAssetUsages
            .Where(row => row.PlayerId == playerId && row.AssetId == assetId && row.RoundNumber >= firstRound)
            .ToDictionaryAsync(row => row.RoundNumber, row => row.UsedQuantity, cancellationToken);

        Dictionary<int, HeldTotals> totalsByRound = await context.PlayerAssetRoundTotals
            .Where(row => row.PlayerId == playerId && row.AssetId == assetId && row.RoundNumber >= firstRound && row.RoundNumber < currentRound)
            .ToDictionaryAsync(row => row.RoundNumber, row => new HeldTotals(row.GrandTotalQuantity, row.TotalWithoutReservesQuantity), cancellationToken);

        totalsByRound[currentRound] = await ReadLiveTotalsAsync(context, playerId, assetId, cancellationToken);

        var rounds = new List<PlayerAssetHistoryRound>();

        for (int roundNumber = firstRound; roundNumber <= currentRound; roundNumber++)
        {
            var production = productionByRound.GetValueOrDefault(roundNumber);
            HeldTotals? totals = totalsByRound.GetValueOrDefault(roundNumber);

            rounds.Add(new PlayerAssetHistoryRound
            {
                RoundNumber = roundNumber,
                RawProduced = production?.Produced ?? 0,
                RawLost = production?.Lost ?? 0,
                RawUsed = usedByRound.GetValueOrDefault(roundNumber),
                RawGrandTotal = totals?.GrandTotal ?? 0,
                RawTotalWithoutReserves = totals?.WithoutReserves ?? 0
            });
        }

        return rounds;
    }

    /// <summary>
    /// What the Player holds now, counted the way <c>RecordAssetTotals</c> counts it when the Round ends.
    /// </summary>
    private static async Task<HeldTotals> ReadLiveTotalsAsync(AscendantEmpireContext context, int playerId, int assetId, CancellationToken cancellationToken)
    {
        var balances = await context.AssetBankBalances
            .Where(balance => balance.Bank.Kind == AssetBankKind.Settlement && balance.Bank.PlayerId == playerId && balance.AssetId == assetId)
            .Select(balance => new { balance.Quantity, balance.ReservedQuantity })
            .ToListAsync(cancellationToken);

        long available = balances.Sum(balance => balance.Quantity);

        return new HeldTotals(GrandTotal: available + balances.Sum(balance => balance.ReservedQuantity), WithoutReserves: available);
    }

    private static async Task<IReadOnlyCollection<PlayerAssetHistorySettlement>> ReadSettlementsAsync(
        AscendantEmpireContext context,
        int playerId,
        int assetId,
        int currentRound,
        bool lastRoundIsRecorded,
        CancellationToken cancellationToken)
    {
        int lastRound = currentRound - 1;

        var rows = await context.PlayerAssetProductions
            .Where(row => row.PlayerId == playerId && row.AssetId == assetId && (row.RoundNumber == currentRound || row.RoundNumber == lastRound))
            .Select(row => new
            {
                row.RoundNumber,
                row.SettlementId,
                row.Settlement.Name,
                row.Settlement.Tier,
                row.Settlement.StructureInstance.CampaignMap.XCoord,
                row.Settlement.StructureInstance.CampaignMap.YCoord,
                row.ProducedQuantity,
                row.LostQuantity
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. rows
                .GroupBy(row => new { row.SettlementId, row.Name, row.Tier, row.XCoord, row.YCoord })
                .Select(group => new PlayerAssetHistorySettlement
                {
                    SettlementId = group.Key.SettlementId,
                    Name = group.Key.Name,
                    Tier = group.Key.Tier,
                    XCoord = group.Key.XCoord,
                    YCoord = group.Key.YCoord,
                    RawProducedThisRound = group.Where(row => row.RoundNumber == currentRound).Sum(row => row.ProducedQuantity),
                    RawLostThisRound = group.Where(row => row.RoundNumber == currentRound).Sum(row => row.LostQuantity),
                    RawProducedLastRound = lastRoundIsRecorded ? group.Where(row => row.RoundNumber == lastRound).Sum(row => row.ProducedQuantity) : null
                })
                .OrderByDescending(settlement => settlement.RawProducedThisRound)
                .ThenByDescending(settlement => settlement.RawProducedLastRound)
                .ThenBy(settlement => settlement.SettlementId)
        ];
    }

    private sealed record HeldTotals(long GrandTotal, long WithoutReserves);
}
