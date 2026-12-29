using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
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
using AscendantEmpire.Domain.Enums.UnitDesigns;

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
/// Each Unit pays its own cost, and the move, the payment and the history are one save. If any Unit cannot take the step, none does. See "Stepping a Force on the battle map" in
/// <c>docs/design/units/unit-movement.md</c>.
/// </remarks>
internal class StepBattleForceHandler(
    ILogger<StepBattleForceHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IBattleMapTerrainReader terrainReader,
    IBattleWitnessReader witnessReader,
    IBattleMovementWriter movementWriter) : IRequestHandler<StepBattleForceRequest, ServiceResultBase>
{
    /// <summary>What a Unit's template says about how it moves on a battle map.</summary>
    private sealed record MovementProfile(string TemplateName, DomainType Domain, MovementClass? MovementClass, long AllowanceRaw, List<string> TagCodes);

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

        int? playerTurnId = await BattleTurnQueueQuery.GetOpenTurnIdAsync(context, request.GameId, request.PlayerId, battle.Id, cancelToken);

        if (playerTurnId is null)
        {
            logger.LogError("Player Id {PlayerId} is taking their turn in Battle Id {BattleId}, but has no open Player Turn to record a step against.", request.PlayerId, battle.Id);

            return Refuse(request, ["Your battle turn is not open, so the force was not moved."]);
        }

        BattleMapTerrain? terrain = await ReadTerrainAsync(context, battle, cancelToken);

        if (terrain is null)
        {
            return Refuse(request, ["The ground could not be read, so the force was not moved."]);
        }

        List<BattleUnit> members = await GetGroupAsync(context, piece, cancelToken);
        BattleMapTerrainTile TileAt(int tileX, int tileY) => terrain.Tiles[(tileY * terrain.Grid.Size) + tileX];
        BattleStep step = new(TileAt(origin.XCoord, origin.YCoord), TileAt(x, y), Beside: (TileAt(x, origin.YCoord), TileAt(origin.XCoord, y)));

        (Dictionary<int, ScaledAmount> costsByBattleUnitId, List<string> refusals) = await PriceStepAsync(context, members, step, cancelToken);

        if (refusals.Count > 0)
        {
            return Refuse(request, [.. refusals]);
        }

        IReadOnlyList<BattleStepWitness> witnesses = await witnessReader.GetWitnessesAsync(context, request.GameId, battle.Id, request.PlayerId, terrain, fromTileId: origin.Id, toTileId: tileId, cancelToken);
        ServiceResultBase stepResult = await movementWriter.StepAsync(context, members, tileId, playerTurnId.Value, witnesses, cancelToken);

        if (stepResult.HasSucceeded == false)
        {
            return Refuse(request, [.. stepResult.Errors]);
        }

        foreach (BattleUnit member in members)
        {
            member.BattleMovementRemaining -= costsByBattleUnitId[member.Id].RawValue;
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

        return SuccessNoContent();
    }

    /// <returns>The ground of the Battle's map, or null when it cannot be read.</returns>
    private async Task<BattleMapTerrain?> ReadTerrainAsync(AscendantEmpireContext context, Battle battle, CancellationToken cancelToken)
    {
        var campaignTile = await context.CampaignMaps
            .Where(tile => tile.CampaignMapId == battle.CampaignMapTileId)
            .Select(tile => new { tile.XCoord, tile.YCoord })
            .SingleOrDefaultAsync(cancelToken);

        if (campaignTile is null)
        {
            logger.LogError("Campaign Map Tile Id {CampaignMapTileId} of Battle Id {BattleId} was not found, so its terrain could not be read.", battle.CampaignMapTileId, battle.Id);

            return null;
        }

        ServiceResult<BattleMapTerrain> terrainResult = await terrainReader.GetAsync(context, battle.GameId, campaignTile.XCoord, campaignTile.YCoord, cancelToken);

        if (terrainResult.HasSucceeded == false)
        {
            logger.LogError("The terrain of Battle Id {BattleId} could not be read: {Reasons}", battle.Id, string.Join("; ", terrainResult.Errors));

            return null;
        }

        return terrainResult.SuccessValue;
    }

    /// <summary>
    /// Asks the battle movement rules what the step costs each Unit, and names every Unit that cannot take it.
    /// </summary>
    private async Task<(Dictionary<int, ScaledAmount> CostsByBattleUnitId, List<string> Refusals)> PriceStepAsync(
        AscendantEmpireContext context,
        List<BattleUnit> members,
        BattleStep step,
        CancellationToken cancelToken)
    {
        int[] templateIds = [.. members.Select(member => member.UnitInstance.UnitTemplateId).Distinct()];

        // Scalars only: the in-memory provider cannot read back the snapshot's damage profiles.
        Dictionary<int, MovementProfile> profilesByTemplateId = await context.CompiledUnitTemplates
            .Where(compiled => templateIds.Contains(compiled.UnitTemplateId))
            .Select(compiled => new
            {
                compiled.UnitTemplateId,
                compiled.DisplayName,
                compiled.MovementDomain,
                compiled.MovementClass,
                compiled.BattlefieldMovementPoints,
                TagCodes = compiled.Capabilities.Select(capability => capability.TagCode).ToList()
            })
            .ToDictionaryAsync(
                compiled => compiled.UnitTemplateId,
                compiled => new MovementProfile(compiled.DisplayName, compiled.MovementDomain, compiled.MovementClass, compiled.BattlefieldMovementPoints, compiled.TagCodes),
                cancelToken);

        Dictionary<int, ScaledAmount> costsByBattleUnitId = [];
        List<string> refusals = [];

        foreach (BattleUnit member in members)
        {
            if (!profilesByTemplateId.TryGetValue(member.UnitInstance.UnitTemplateId, out MovementProfile? profile))
            {
                logger.LogError("Battle Unit Id {BattleUnitId} has no compiled snapshot for Unit Template Id {UnitTemplateId}, so it cannot step.", member.Id, member.UnitInstance.UnitTemplateId);
                refusals.Add($"{StepForceHandler.DescribeUnit(member.UnitInstance, templateName: "Unit")}: How it moves is unknown.");

                continue;
            }

            BattleMover mover = new(
                profile.Domain,
                profile.MovementClass,
                profile.TagCodes,
                Allowance: ScaledAmount.FromRaw(profile.AllowanceRaw),
                Remaining: ScaledAmount.FromRaw(member.BattleMovementRemaining));

            BattleStepOutcome outcome = BattleMovementRules.EvaluateStep(mover, step);

            if (outcome.IsAllowed)
            {
                costsByBattleUnitId[member.Id] = outcome.Cost.Value;

                continue;
            }

            if (outcome.Refusal.IsRuleFault)
            {
                logger.LogError("The battle movement rules could not judge a step by Battle Unit Id {BattleUnitId}: {Reason}", member.Id, outcome.Refusal.Reason);
            }

            refusals.Add($"{StepForceHandler.DescribeUnit(member.UnitInstance, profile.TemplateName)}: {outcome.Refusal.Reason}");
        }

        return (costsByBattleUnitId, refusals);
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
            .Include(member => member.UnitInstance)
            .Where(member => member.BattleId == piece.BattleId && member.BattleGroupNumber == piece.BattleGroupNumber && member.BattleMapTileId == piece.BattleMapTileId)
            .Where(member => unit.CommandId == null ? member.UnitInstanceId == unit.Id : member.UnitInstance.CommandId == unit.CommandId)
            .Where(member => member.HealthyCount + member.InjuredCount > 0)
            .OrderBy(member => member.Id)
            .ToListAsync(cancelToken);
    }

    private ServiceResultBase Refuse(StepBattleForceRequest request, string[] errors)
    {
        logger.LogWarning("Stepping Battle Unit Id {BattleUnitId} {Direction} for Player Id {PlayerId} was refused: {Reasons}",
            request.BattleUnitId, request.Direction, request.PlayerId, string.Join("; ", errors));

        return Fail(errors);
    }
}
