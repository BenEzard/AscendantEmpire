using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Domain.Entities.Battles;

using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Battles.Services;

/// <inheritdoc cref="IBattleMovementWriter"/>
internal sealed class BattleMovementWriter(ILogger<BattleMovementWriter> logger, IPlayerTurnService playerTurnService) : IBattleMovementWriter
{
    /// <inheritdoc />
    public async Task<ServiceResultBase> StepAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<BattleUnit> units,
        int destinationTileId,
        int playerTurnId,
        IReadOnlyCollection<BattleStepWitness> witnesses,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(witnesses);

        if (units.Count == 0 || units.Any(unit => unit.BattleMapTileId is null || unit.BattleMapTileId == destinationTileId))
        {
            logger.LogError("Battle Unit Ids {BattleUnitIds} cannot step onto Battle Map Tile Id {TileId}, because they are not all standing on another tile.",
                string.Join(", ", units.Select(unit => unit.Id)), destinationTileId);

            return Fail("Only a deployed force can step, and only onto another tile.");
        }

        // Allocated before anything is staged, so a refusal leaves the context as it was.
        ServiceResult<TurnSequenceBlock> sequenceResult = await playerTurnService.AllocateSequenceAsync(context, playerTurnId, count: 1, cancelToken);

        if (sequenceResult.HasSucceeded == false)
        {
            logger.LogWarning("No sequence number could be allocated from Player Turn Id {PlayerTurnId}, so the step of Battle Unit Ids {BattleUnitIds} was not made: {Reasons}",
                playerTurnId, string.Join(", ", units.Select(unit => unit.Id)), string.Join("; ", sequenceResult.Errors));

            return Fail("The step could not be recorded, so the force was not moved.");
        }

        int turnSequence = sequenceResult.SuccessValue.First;

        foreach (BattleUnit unit in units)
        {
            context.BattleMovementHistory.Add(new BattleMovementHistory
            {
                GameId = unit.UnitInstance.GameId,
                BattleId = unit.BattleId,
                BattleUnitId = unit.Id,
                UnitInstanceId = unit.UnitInstanceId,
                CommandId = unit.UnitInstance.CommandId,
                PlayerId = unit.UnitInstance.PlayerId,
                UnitTemplateId = unit.UnitInstance.UnitTemplateId,
                FromBattleMapTileId = unit.BattleMapTileId!.Value,
                ToBattleMapTileId = destinationTileId,
                PlayerTurnId = playerTurnId,
                TurnSequence = turnSequence
            });

            unit.BattleMapTileId = destinationTileId;
        }

        int gameId = units.First().UnitInstance.GameId;

        context.BattleMovementWitnesses.AddRange(witnesses.Select(witness => new BattleMovementWitness
        {
            GameId = gameId,
            PlayerTurnId = playerTurnId,
            TurnSequence = turnSequence,
            PlayerId = witness.PlayerId,
            SawFrom = witness.SawFrom,
            SawTo = witness.SawTo
        }));

        return Succeed();
    }
}
