using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions.Checks;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;

/// <summary>
/// Reads the Forces a Player could still move in Battles where it is currently their battle Turn.
/// </summary>
/// <remarks>
/// Shared by the prompts on ending a campaign Turn, which covers every such Battle, and on ending a battle Turn, which covers only its own.
/// A divided Unit is reported once, by its piece with the most movement left, because the client tells prompts apart by Unit.
/// </remarks>
internal static class BattleForceMovementQuery
{
    /// <param name="battleId">The one Battle to look in, or null for all of them.</param>
    public static async Task<IReadOnlyList<PossibleAction>> GetAsync(AscendantEmpireContext context, int gameId, int playerId, int? battleId, CancellationToken cancelToken)
    {
        var idleBattleUnits = await context.BattleUnits
            .Where(t => battleId == null || t.BattleId == battleId)
            .Where(t => t.UnitInstance.GameId == gameId)
            .Where(t => t.UnitInstance.PlayerId == playerId)
            .Where(t => t.BattleMapTileId != null)
            .Where(t => t.HealthyCount + t.InjuredCount > 0)
            // Movement on a Battle Map always costs 1 MP, which is one whole Scale 1,000 unit of the raw fixed-point value stored on the Force.
            .Where(t => t.BattleMovementRemaining >= ScaledAmount.Scale)
            .Where(t => context.TurnQueueParticipants.Any(participant =>
                participant.PlayerId == playerId
                && participant.Status == TurnQueueParticipantStatus.TakingTurn
                && participant.IsActiveInLane
                && participant.TurnQueue.QueueType == TurnQueueType.Battle
                && participant.TurnQueue.IsCompleted == false
                && participant.TurnQueue.BattleId == t.BattleId))
            .OrderBy(t => t.UnitInstanceId)
            .Select(t => new
            {
                Id = t.UnitInstanceId,
                t.UnitInstance.UnitTemplateId,
                TemplateName = t.UnitInstance.UnitTemplate.Compiled!.DisplayName,
                t.BattleMovementRemaining,
                t.UnitInstance.UnitTemplate.Compiled!.BattlefieldMovementPoints,
                t.UnitInstance.HealthyCount,
                t.UnitInstance.InjuredCount,
                t.UnitInstance.InitialStrength,
                Coord = new Coord(t.UnitInstance.CampaignMap.XCoord, t.UnitInstance.CampaignMap.YCoord),
            })
            .ToListAsync(cancelToken);

        return [.. idleBattleUnits.GroupBy(t => t.Id).Select(pieces => pieces.MaxBy(t => t.BattleMovementRemaining)!).Select(t =>
            new PossibleAction
            {
                Category = InformationCategory.Military,
                Type = PossibleActionType.ForceNeedsOrders,
                Description = ForceMovementDescription.Describe(t.TemplateName, t.BattleMovementRemaining, t.BattlefieldMovementPoints),
                Id = t.Id,
                Coord = t.Coord,
                RecordTypeId = (int)RecordType.Unit, // TODO: Determine whether this is a Unit or a Command
                UnitTemplateId = t.UnitTemplateId,
                HealthyCount = t.HealthyCount,
                InjuredCount = t.InjuredCount,
                InitialStrength = t.InitialStrength
            })];
    }
}
