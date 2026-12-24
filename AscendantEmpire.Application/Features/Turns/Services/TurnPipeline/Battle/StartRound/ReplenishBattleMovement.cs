using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartRound;

/// <summary>
/// Restores every Force on the Battle's map, whoever owns it, to its full battle movement allowance as a battle Round opens.
/// </summary>
/// <remarks>
/// <para>
/// Nothing carries over: the pool is set to the compiled allowance whatever was left in it. Round 1 is included, so a Force that spent its movement in an earlier Battle starts the next one full.
/// </para>
/// <para>
/// Works on <see cref="TurnPipelineContextData.SharedDbContext"/> rather than a context of its own. When a Battle commences, its Forces' starting tiles are not yet committed, so another connection
/// would not see them.
/// </para>
/// </remarks>
internal class ReplenishBattleMovement(ILogger<ReplenishBattleMovement> logger) : IStartBattleRoundProcess
{
    public string ItemName => "Replenish Battle Movement";

    public int ExecutionOrder => (int)StartBattleRoundProcessOrder.ReplenishBattleMovement;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        if (context.BattleId is not int battleId || context.SharedDbContext is not AscendantEmpireContext db)
        {
            logger.LogError("{ItemName} was given a start-of-Round context with no Battle Id or no shared database context for Game Id {GameId}.", ItemName, context.GameId);

            return $"{ItemName} needs a Battle Id and a shared database context.";
        }

        var battle = await db.Battles.SingleOrDefaultAsync(b => b.Id == battleId && b.GameId == context.GameId);

        if (battle is null)
        {
            return $"{ItemName} could not find Battle Id {battleId} in Game Id {context.GameId}.";
        }

        if (battle.MovementReplenishedOnRound >= context.CurrentRoundNumber)
        {
            return string.Empty;
        }

        List<UnitInstance> forces = await db.UnitInstances
            .Where(unit => unit.GameId == battle.GameId)
            .Where(unit => unit.CampaignMapTileId == battle.CampaignMapTileId)
            .Where(unit => unit.BattleMapTileId != null)
            .Where(unit => unit.HealthyCount + unit.InjuredCount > 0)
            .ToListAsync();

        int[] templateIds = [.. forces.Select(force => force.UnitTemplateId).Distinct()];

        // Scalars only: the in-memory provider cannot read back the snapshot's damage profiles.
        Dictionary<int, long> allowanceByTemplateId = await db.CompiledUnitTemplates
            .Where(compiled => templateIds.Contains(compiled.UnitTemplateId))
            .Select(compiled => new { compiled.UnitTemplateId, compiled.BattlefieldMovementPoints })
            .ToDictionaryAsync(compiled => compiled.UnitTemplateId, compiled => compiled.BattlefieldMovementPoints);

        foreach (UnitInstance force in forces)
        {
            if (allowanceByTemplateId.TryGetValue(force.UnitTemplateId, out long allowanceRaw) == false)
            {
                // Skipped rather than failed: the pipeline is fail-fast, so an error here would leave the Battle unable to open its Round.
                logger.LogWarning(
                    "Unit Instance Id {UnitInstanceId} has no compiled snapshot for Unit Template Id {UnitTemplateId}, so its battle movement was not replenished in battle Round {RoundNumber}.",
                    force.Id,
                    force.UnitTemplateId,
                    context.CurrentRoundNumber);

                continue;
            }

            force.BattleMovementRemaining = allowanceRaw;
        }

        battle.MovementReplenishedOnRound = context.CurrentRoundNumber;

        await db.SaveChangesAsync();

        return string.Empty;
    }
}
