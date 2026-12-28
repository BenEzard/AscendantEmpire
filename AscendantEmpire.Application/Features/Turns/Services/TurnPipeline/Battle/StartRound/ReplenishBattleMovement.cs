using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Battles;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartRound;

/// <summary>
/// Restores every Force in the Battle, whoever owns it and whether or not it is deployed, to its full battle movement allowance as a battle Round opens.
/// </summary>
/// <remarks>
/// <para>
/// Nothing carries over: the pool is set to the compiled allowance whatever was left in it. Round 1 is included, as a Force joins a Battle with none. Each piece of a divided Unit has a pool of its own.
/// </para>
/// <para>
/// When a Battle starts, its Forces' place in it is not yet committed, so only <see cref="TurnPipelineContextData.SharedDbContext"/> can see them.
/// </para>
/// </remarks>
internal class ReplenishBattleMovement(ILogger<ReplenishBattleMovement> logger) : IStartBattleRoundProcess
{
    public string ItemName => "Replenish Battle Movement";

    public int ExecutionOrder => (int)StartBattleRoundProcessOrder.ReplenishBattleMovement;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        if (context.BattleId is not int battleId)
        {
            logger.LogError("{ItemName} was given a start-of-Round context with no Battle Id for Game Id {GameId}.", ItemName, context.GameId);

            return $"{ItemName} needs a Battle Id.";
        }

        AscendantEmpireContext db = context.SharedDbContext;

        var battle = await db.Battles.SingleOrDefaultAsync(b => b.Id == battleId && b.GameId == context.GameId);

        if (battle is null)
        {
            return $"{ItemName} could not find Battle Id {battleId} in Game Id {context.GameId}.";
        }

        if (battle.MovementReplenishedOnRound >= context.CurrentRoundNumber)
        {
            return string.Empty;
        }

        List<BattleUnit> battleUnits = await db.BattleUnits
            .Include(battleUnit => battleUnit.UnitInstance)
            .Where(battleUnit => battleUnit.BattleId == battle.Id)
            .Where(battleUnit => battleUnit.HealthyCount + battleUnit.InjuredCount > 0)
            .ToListAsync();

        int[] templateIds = [.. battleUnits.Select(battleUnit => battleUnit.UnitInstance.UnitTemplateId).Distinct()];

        // Scalars only: the in-memory provider cannot read back the snapshot's damage profiles.
        Dictionary<int, long> allowanceByTemplateId = await db.CompiledUnitTemplates
            .Where(compiled => templateIds.Contains(compiled.UnitTemplateId))
            .Select(compiled => new { compiled.UnitTemplateId, compiled.BattlefieldMovementPoints })
            .ToDictionaryAsync(compiled => compiled.UnitTemplateId, compiled => compiled.BattlefieldMovementPoints);

        foreach (BattleUnit battleUnit in battleUnits)
        {
            int templateId = battleUnit.UnitInstance.UnitTemplateId;

            if (allowanceByTemplateId.TryGetValue(templateId, out long allowanceRaw) == false)
            {
                // Skipped rather than failed: the pipeline is fail-fast, so an error here would leave the Battle unable to open its Round.
                logger.LogWarning(
                    "Unit Instance Id {UnitInstanceId} has no compiled snapshot for Unit Template Id {UnitTemplateId}, so its battle movement was not replenished in battle Round {RoundNumber}.",
                    battleUnit.UnitInstanceId,
                    templateId,
                    context.CurrentRoundNumber);

                continue;
            }

            battleUnit.BattleMovementRemaining = allowanceRaw;
        }

        battle.MovementReplenishedOnRound = context.CurrentRoundNumber;

        await db.SaveChangesAsync();

        return string.Empty;
    }
}
