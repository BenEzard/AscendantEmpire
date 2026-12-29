using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;
using AscendantEmpire.FrontendContracts.Turns.EndBattleTurn;
using AscendantEmpire.FrontendContracts.Turns.EndCampaignTurnOrder;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Handlers;

/// <summary>
/// Ends the Player's Turn on a Battle, handing play to whoever is next on its lane.
/// </summary>
/// <param name="Force">End the Turn even if Forces can still move. Otherwise those Forces are reported back and the Turn keeps running.</param>
public record EndBattleTurnRequest(int GameId, int PlayerId, int BattleId, bool Force) : IRequest<ServiceResult<EndBattleTurnOutcome>>;

public record EndBattleTurnOutcome : IEndBattleTurnOutcome
{
    public required bool TurnEnded { get; init; }

    public IReadOnlyList<PossibleAction> PossibleActions { get; init; } = [];

    IReadOnlyCollection<IPossibleAction> IEndBattleTurnOutcome.PossibleActions => PossibleActions;
}

internal sealed class EndBattleTurnHandler(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IBattleRoundService battleRoundService
) : IRequestHandler<EndBattleTurnRequest, ServiceResult<EndBattleTurnOutcome>>
{
    public async Task<ServiceResult<EndBattleTurnOutcome>> Handle(EndBattleTurnRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        int? turnQueueId = await BattleTurnQueueQuery.OpenForPlayer(context, request.GameId, request.PlayerId)
            .Where(queue => queue.BattleId == request.BattleId)
            .Select(queue => (int?)queue.Id)
            .SingleOrDefaultAsync(cancelToken);

        if (turnQueueId is null)
        {
            return ServiceResult<EndBattleTurnOutcome>.NotFound($"Battle Id {request.BattleId} is not a Battle you are fighting.");
        }

        if (request.Force == false)
        {
            // Empty when it is not this Player's Turn, which the round service then refuses.
            IReadOnlyList<PossibleAction> possibleActions = await BattleForceMovementQuery.GetForBattleAsync(context, request.GameId, request.PlayerId, request.BattleId, cancelToken);

            if (possibleActions.Count > 0)
            {
                return ServiceResult<EndBattleTurnOutcome>.Succeed(new EndBattleTurnOutcome { TurnEnded = false, PossibleActions = possibleActions });
            }
        }

        ServiceResultBase endResult = await battleRoundService.EndTurnAsync(context, turnQueueId.Value, request.PlayerId, cancelToken);

        if (endResult.HasSucceeded == false)
        {
            return endResult.StatusCode == ServiceResultStatus.NotFound
                ? ServiceResult<EndBattleTurnOutcome>.NotFound(endResult.Errors)
                : ServiceResult<EndBattleTurnOutcome>.Fail(endResult.Errors);
        }

        return ServiceResult<EndBattleTurnOutcome>.Succeed(new EndBattleTurnOutcome { TurnEnded = true });
    }
}
