using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.EndRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.EndTurn;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartTurn;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <inheritdoc cref="IBattleRoundService" />
internal class BattleRoundService(
    ILogger<BattleRoundService> logger,
    IPlayerTurnService playerTurnService,
    ITurnServicePipeline<IStartBattleRoundProcess> startBattleRoundPipeline,
    ITurnServicePipeline<IEndBattleRoundProcess> endBattleRoundPipeline,
    ITurnServicePipeline<IStartBattleTurnProcess> startBattleTurnPipeline,
    ITurnServicePipeline<IEndBattleTurnProcess> endBattleTurnPipeline)
    : TurnRoundService<IStartBattleRoundProcess, IEndBattleRoundProcess, IStartBattleTurnProcess, IEndBattleTurnProcess>(
        logger,
        _LANE_SETTINGS,
        playerTurnService,
        startBattleRoundPipeline,
        endBattleRoundPipeline,
        startBattleTurnPipeline,
        endBattleTurnPipeline), IBattleRoundService
{
    private static readonly TurnLaneSettings _LANE_SETTINGS = new(
        TurnDuration: null,
        StartRound: TurnPipelineType.StartBattleRound,
        EndRound: TurnPipelineType.EndBattleRound,
        StartTurn: TurnPipelineType.StartBattleTurn,
        EndTurn: TurnPipelineType.EndBattleTurn);

    protected override IQueryable<TurnQueue> OpenLanes(AscendantEmpireContext context)
    {
        return context.TurnQueues
            .Where(queue => queue.QueueType == TurnQueueType.Battle)
            .Where(queue => queue.BattleId != null)
            .Where(queue => queue.IsCompleted == false);
    }
}
