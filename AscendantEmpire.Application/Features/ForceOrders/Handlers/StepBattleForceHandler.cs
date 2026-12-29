using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to step a Command, one of its groups or a lone Unit onto one of the eight tiles next to it on the battle map.
/// </summary>
/// <param name="BattleUnitId">Any <see cref="BattleUnit"/> of the group. The rest of the group moves with it.</param>
public record StepBattleForceRequest(int GameId, int PlayerId, int BattleUnitId, MoveDirection Direction) : IRequest<ServiceResultBase>;

internal class StepBattleForceRequestValidator : Validator<StepBattleForceRequest>
{
    public StepBattleForceRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.BattleUnitId)
            .GreaterThan(0).WithMessage("The force to move is required.");

        RuleFor(x => x.Direction)
            .IsInEnum().WithMessage("Direction must be one of the eight compass directions.");
    }
}

/// <summary>
/// Moves one group a single tile across the battle map.
/// </summary>
/// <remarks>
/// It neither checks nor spends battle movement, ignores the ground, and records no history. All of that is COMM-12. See "Stepping a Force on the battle map" in
/// <c>docs/design/units/unit-movement.md</c>.
/// </remarks>
internal class StepBattleForceHandler(
    ILogger<StepBattleForceHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IBattleMapTerrainReader terrainReader) : IRequestHandler<StepBattleForceRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(StepBattleForceRequest request, CancellationToken cancelToken)
    {
        ValidationResult validationResult = new StepBattleForceRequestValidator().Validate(request);

        if (!validationResult.IsValid)
        {
            return Refuse(request, [.. validationResult.Errors.Select(e => e.ErrorMessage)]);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        BattleUnit? piece = await context.BattleUnits
            .Include(piece => piece.UnitInstance)
            .SingleOrDefaultAsync(piece => piece.Id == request.BattleUnitId && piece.UnitInstance.GameId == request.GameId, cancelToken);

        if (piece is null)
        {
            logger.LogWarning("Battle Unit Id {BattleUnitId} was not found in Game Id {GameId}.", request.BattleUnitId, request.GameId);

            return NotFound("This force is no longer in the battle.");
        }

        if (piece.UnitInstance.PlayerId != request.PlayerId)
        {
            logger.LogWarning("Player Id {PlayerId} tried to move Battle Unit Id {BattleUnitId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, piece.Id, piece.UnitInstance.PlayerId);

            return new ServiceResultBase { StatusCode = ServiceResultStatus.Forbidden, Errors = ["This force does not belong to you."] };
        }

        if (piece.BattleMapTileId is null)
        {
            return Refuse(request, ["This force has not been deployed yet."]);
        }

        if (piece.HealthyCount + piece.InjuredCount <= 0)
        {
            return Refuse(request, ["This force has no troops left to move."]);
        }

        // Read before the tile is checked, so that anything moved after this point changes its RowVersion and fails the save below.
        Battle battle = await context.Battles.SingleAsync(battle => battle.Id == piece.BattleId, cancelToken);

        if (await BattleTurnQueueQuery.IsTakingTurnAsync(context, request.GameId, request.PlayerId, battle.Id, cancelToken) == false)
        {
            return Refuse(request, ["You can only move your forces during your own battle turn."]);
        }

        BattleMap origin = await context.BattleMap.AsNoTracking().SingleAsync(tile => tile.Id == piece.BattleMapTileId, cancelToken);
        int mapSize = await context.GameIndex.Where(game => game.Id == request.GameId).Select(game => game.BattleMapSize).SingleAsync(cancelToken);
        (int deltaX, int deltaY) = MapDirections.GetDelta(request.Direction);
        int x = origin.XCoord + deltaX;
        int y = origin.YCoord + deltaY;

        if (IsInsideBorder(mapSize, x, y) == false)
        {
            return Refuse(request, ["Forces cannot move outside of the battlefield unless a retreat has been declared."]);
        }

        int tileId = await context.BattleMap
            .Where(tile => tile.BattleMapIndexId == origin.BattleMapIndexId && tile.XCoord == x && tile.YCoord == y)
            .Select(tile => tile.Id)
            .SingleAsync(cancelToken);

        bool isOccupied = await context.BattleUnits.AnyAsync(other => other.BattleId == battle.Id && other.BattleMapTileId == tileId && other.HealthyCount + other.InjuredCount > 0, cancelToken);

        if (isOccupied)
        {
            return Refuse(request, ["Another force is already on that tile."]);
        }

        List<BattleUnit> members = await GetGroupAsync(context, piece, cancelToken);

        foreach (BattleUnit member in members)
        {
            member.BattleMapTileId = tileId;
        }

        battle.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await context.SaveChangesAsync(cancelToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Refuse(request, ["The battle has changed since you gave this order, so the force was not moved. Try again."]);
        }

        logger.LogInformation("Player Id {PlayerId} stepped the group of Battle Unit Id {BattleUnitId} {Direction} to ({X}, {Y}) in Battle Id {BattleId}.",
            request.PlayerId, piece.Id, request.Direction, x, y, battle.Id);

        await LogStepCostPreviewAsync(context, request, battle, origin, x, y, [.. members.Select(member => member.Id)], cancelToken);

        return SuccessNoContent();
    }

    /// <summary>
    /// Logs what the battle movement rules would have made of a step that was just taken for free.
    /// </summary>
    // TODO COMM-12: Remove this once a step spends its cost.
    private async Task LogStepCostPreviewAsync(AscendantEmpireContext context, StepBattleForceRequest request, Battle battle, BattleMap origin, int x, int y, int[] battleUnitIds, CancellationToken cancelToken)
    {
        var campaignTile = await context.CampaignMaps
            .Where(tile => tile.CampaignMapId == battle.CampaignMapTileId)
            .Select(tile => new { tile.XCoord, tile.YCoord })
            .SingleOrDefaultAsync(cancelToken);

        if (campaignTile is null)
        {
            return;
        }

        ServiceResult<BattleMapTerrain> terrainResult = await terrainReader.GetAsync(context, request.GameId, campaignTile.XCoord, campaignTile.YCoord, cancelToken);

        if (terrainResult.HasSucceeded == false)
        {
            logger.LogWarning("Step cost preview: the terrain of Battle Id {BattleId} could not be read: {Reasons}", battle.Id, string.Join("; ", terrainResult.Errors));
            return;
        }

        BattleMapTerrain terrain = terrainResult.SuccessValue!;
        BattleMapTerrainTile TileAt(int tileX, int tileY) => terrain.Tiles[(tileY * terrain.Grid.Size) + tileX];
        BattleStep step = new(TileAt(origin.XCoord, origin.YCoord), TileAt(x, y), Beside: (TileAt(x, origin.YCoord), TileAt(origin.XCoord, y)));

        var units = await context.BattleUnits
            .Where(member => battleUnitIds.Contains(member.Id))
            .OrderBy(member => member.Id)
            .Select(member => new
            {
                member.Id,
                member.BattleMovementRemaining,
                member.UnitInstance.UnitTemplate.Compiled!.MovementDomain,
                member.UnitInstance.UnitTemplate.Compiled.MovementClass,
                member.UnitInstance.UnitTemplate.Compiled.BattlefieldMovementPoints,
                TagCodes = member.UnitInstance.UnitTemplate.Compiled.Capabilities.Select(capability => capability.TagCode).ToList(),
            })
            .ToListAsync(cancelToken);

        foreach (var unit in units)
        {
            BattleMover mover = new(
                unit.MovementDomain,
                unit.MovementClass,
                unit.TagCodes,
                Allowance: ScaledAmount.FromRaw(unit.BattlefieldMovementPoints),
                Remaining: ScaledAmount.FromRaw(unit.BattleMovementRemaining));

            BattleStepOutcome outcome = BattleMovementRules.EvaluateStep(mover, step);

            if (outcome.IsAllowed)
            {
                logger.LogInformation("Step cost preview: Battle Unit Id {BattleUnitId} stepping {Direction} onto {Ground} would pay {Cost} of {Remaining}.",
                    unit.Id, request.Direction, step.Target.BattleMapBiomeTypeId, outcome.Cost.Value.ToDecimal(), mover.Remaining.ToDecimal());
            }
            else
            {
                logger.LogInformation("Step cost preview: Battle Unit Id {BattleUnitId} stepping {Direction} onto {Ground} would be refused: {Reason}",
                    unit.Id, request.Direction, step.Target.BattleMapBiomeTypeId, outcome.Refusal.Reason);
            }
        }
    }

    private static bool IsInsideBorder(int mapSize, int x, int y)
    {
        const int first = BattleMapGenerator.BORDER_WIDTH;
        int last = mapSize - 1 - first;

        return x >= first && x <= last && y >= first && y <= last;
    }

    /// <summary>Everything with troops left that stands with the piece as one Force, the piece included.</summary>
    private static Task<List<BattleUnit>> GetGroupAsync(AscendantEmpireContext context, BattleUnit piece, CancellationToken cancelToken)
    {
        UnitInstance unit = piece.UnitInstance;

        return context.BattleUnits
            .Where(member => member.BattleId == piece.BattleId && member.BattleGroupNumber == piece.BattleGroupNumber && member.BattleMapTileId == piece.BattleMapTileId)
            .Where(member => unit.CommandId == null ? member.UnitInstanceId == unit.Id : member.UnitInstance.CommandId == unit.CommandId)
            .Where(member => member.HealthyCount + member.InjuredCount > 0)
            .ToListAsync(cancelToken);
    }

    private ServiceResultBase Refuse(StepBattleForceRequest request, string[] errors)
    {
        logger.LogWarning("Stepping Battle Unit Id {BattleUnitId} {Direction} for Player Id {PlayerId} was refused: {Reasons}",
            request.BattleUnitId, request.Direction, request.PlayerId, string.Join("; ", errors));

        return Fail(errors);
    }
}
