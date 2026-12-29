using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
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
/// Shared by the prompts on ending a campaign Turn, which has one for each such Battle, and on ending a battle Turn, which has one for each Unit in it.
/// A divided Unit is counted once, by its piece with the most movement left.
/// </remarks>
internal static class BattleForceMovementQuery
{
    /// <summary>
    /// One action for each Unit that could still move in a Battle.
    /// </summary>
    public static async Task<IReadOnlyList<PossibleAction>> GetForBattleAsync(AscendantEmpireContext context, int gameId, int playerId, int battleId, CancellationToken cancelToken)
    {
        return [.. (await ReadAsync(context, gameId, playerId, battleId, cancelToken)).Select(unit => unit.Action)];
    }

    /// <summary>
    /// One action for each Battle that has Units that could still move.
    /// </summary>
    public static async Task<IReadOnlyList<PossibleAction>> GetByBattleAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken)
    {
        var movableUnits = await ReadAsync(context, gameId, playerId, battleId: null, cancelToken);

        return [.. movableUnits.GroupBy(unit => unit.BattleId).OrderBy(battle => battle.Key).Select(battle =>
        {
            Coord coord = battle.First().Action.Coord!;
            int unitCount = battle.Count();

            return new PossibleAction
            {
                Category = InformationCategory.Military,
                Type = PossibleActionType.BattleNeedsOrders,
                Description = $"Battle at {coord}: {unitCount} {(unitCount == 1 ? "unit" : "units")} can still move",
                Id = battle.Key,
                Coord = coord,
                RecordTypeId = (int)RecordType.None
            };
        })];
    }

    private static async Task<IReadOnlyList<(int BattleId, PossibleAction Action)>> ReadAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        int? battleId,
        CancellationToken cancelToken)
    {
        var battleUnits = await context.BattleUnits
            .Where(t => battleId == null || t.BattleId == battleId)
            .Where(t => t.UnitInstance.GameId == gameId)
            .Where(t => t.UnitInstance.PlayerId == playerId)
            .Where(t => t.BattleMapTileId != null)
            .Where(t => t.HealthyCount + t.InjuredCount > 0)
            .Where(t => context.TurnQueueParticipants.Any(participant =>
                participant.PlayerId == playerId
                && participant.Status == TurnQueueParticipantStatus.TakingTurn
                && participant.IsActiveInLane
                && participant.TurnQueue.QueueType == TurnQueueType.Battle
                && participant.TurnQueue.IsCompleted == false
                && participant.TurnQueue.BattleId == t.BattleId))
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
                t.BattleId,
                t.UnitInstance.CommandId,
                t.BattleGroupNumber,
                // The cheapest step costs 1, but a Unit with its full allowance can always take one step for whatever it has.
                CanStep = t.UnitInstance.UnitTemplate.Compiled!.BattlefieldMovementPoints > 0
                    && (t.BattleMovementRemaining >= ScaledAmount.Scale || t.BattleMovementRemaining >= t.UnitInstance.UnitTemplate.Compiled!.BattlefieldMovementPoints)
            })
            .ToListAsync(cancelToken);

        // A group steps only while every one of its Units can.
        var movableUnits = battleUnits
            .GroupBy(t => (t.BattleId, Force: ForceKey.Of(t.Id, t.CommandId), t.BattleGroupNumber))
            .Where(group => group.All(t => t.CanStep))
            .SelectMany(group => group);

        return [.. movableUnits.GroupBy(t => t.Id).OrderBy(pieces => pieces.Key).Select(pieces => pieces.MaxBy(t => t.BattleMovementRemaining)!).Select(t =>
            (t.BattleId, new PossibleAction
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
            }))];
    }
}
