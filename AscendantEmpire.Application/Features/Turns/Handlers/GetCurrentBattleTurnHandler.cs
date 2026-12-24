using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.Turns.GetCurrentBattleTurn;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Handlers;

/// <summary>
/// Reads whose Turn it is on a Battle the Player is fighting.
/// </summary>
public record GetCurrentBattleTurnRequest(int GameId, int PlayerId, int BattleId) : IRequest<ServiceResult<CurrentBattleTurn>>;

internal sealed class GetCurrentBattleTurnHandler(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IPlayerRelationshipReader relationshipReader
) : IRequestHandler<GetCurrentBattleTurnRequest, ServiceResult<CurrentBattleTurn>>
{
    public async Task<ServiceResult<CurrentBattleTurn>> Handle(GetCurrentBattleTurnRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        CurrentBattleTurn? currentTurn = await BattleTurnQueueQuery.OpenForPlayer(context, request.GameId, request.PlayerId)
            .Where(queue => queue.BattleId == request.BattleId)
            .SelectMany(queue => queue.TurnQueueParticipants)
            .Where(participant => participant.IsActiveInLane && participant.Status == TurnQueueParticipantStatus.TakingTurn)
            .Select(participant => new CurrentBattleTurn
            {
                BattleId = request.BattleId,
                PlayerId = participant.PlayerId,
                FactionName = participant.Player.FactionName,
                TurnOrder = participant.TurnOrder,
                RoundNumber = participant.TurnQueue.CurrentRoundNumber,
                IsYourTurn = participant.PlayerId == request.PlayerId
            })
            .SingleOrDefaultAsync(cancelToken);

        if (currentTurn is null)
        {
            return ServiceResult<CurrentBattleTurn>.NotFound($"Battle Id {request.BattleId} has no battle Turn in progress that you are part of.");
        }

        if (currentTurn.IsYourTurn)
        {
            return ServiceResult<CurrentBattleTurn>.Succeed(currentTurn);
        }

        IReadOnlySet<int> metPlayerIds = await relationshipReader.GetMetPlayerIdsAsync(context, request.GameId, request.PlayerId, cancelToken);

        return ServiceResult<CurrentBattleTurn>.Succeed(
            metPlayerIds.Contains(currentTurn.PlayerId) ? currentTurn : currentTurn with { FactionName = UnknownPeople.DISPLAY_NAME });
    }
}
