using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.ForceOrders.Movement.Strategies;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.BackendContracts.ForceOrders.StepForce;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to step a Force onto one of the eight tiles next to it on the campaign map.
/// </summary>
/// <remarks>
/// <para>
/// Deliberately not a <c>ForceOrder</c>. An order is a standing instruction carried across turns and worked through a step at a time; this is a
/// single immediate move the player asked for and can see the result of, so it resolves here and now. <c>MoveForceRequest</c> remains the seat of
/// the multi-turn pathfound order.
/// </para>
/// <para>The direction is resolved against the Force's current tile, so the caller never names a destination and cannot move it somewhere distant.</para>
/// <para>Naming any Unit of a Command steps the whole Command, together or not at all. Each Unit pays its own domain's cost from its own movement.</para>
/// </remarks>
public record StepForceRequest(
    int GameId,
    int PlayerId,
    int UnitInstanceId,
    MoveDirection Direction
) : IRequest<ServiceResult<StepForceResult>>;

internal class StepForceRequestValidator : Validator<StepForceRequest>
{
    public StepForceRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.UnitInstanceId)
            .GreaterThan(0).WithMessage("Unit Instance Id is required.");

        RuleFor(x => x.Direction)
            .IsInEnum().WithMessage("Direction must be one of the eight compass directions.");
    }
}

internal class StepForceHandler(
    ILogger<StepForceHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IMediator mediator,
    IOwnCampaignTurnService ownCampaignTurnService,
    IEnumerable<IMovementDomainStrategy> movementDomainStrategies,
    IForceLifecycleWriter forceLifecycleWriter,
    IBattleEngagementService battleEngagementService,
    ISpottingService spottingService,
    ISpottedForceReader spottedForceReader,
    IPlayerMapResourceDiscoveryService mapResourceDiscoveryService
) : IRequestHandler<StepForceRequest, ServiceResult<StepForceResult>>
{
    /// <summary>
    /// The most Turn-ends a single step is allowed to cost a Force before the step is refused outright.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Movement debt is uncapped, so without a bound one step onto a sufficiently expensive tile could park a Force for an arbitrary stretch of the
    /// game. This is the honest form of the gate the old 50% threshold was reaching for: a limit expressed in Turns, which is the cost the player
    /// actually pays, rather than as a proportion of the tile that a slow Force could never reach whatever it did.
    /// </para>
    /// <para>
    /// It refuses nothing under the authored terrain — the most expensive step is swimming a Medium river into Hilly Jungle in Stealth at 6, which holds
    /// even a 1 point Force for 6 Turns — and exists to bound a future high-cost biome rather than to shape play today.
    /// </para>
    /// </remarks>
    private const int _MAX_STRANDED_TURNS = 6;

    public async Task<ServiceResult<StepForceResult>> Handle(StepForceRequest request, CancellationToken cancelToken)
    {
        var validator = new StepForceRequestValidator();
        var validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(StepForceRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));
            return ServiceResult<StepForceResult>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Tracked, not AsNoTracking: these are the rows the step writes back to. The current tile comes with them, because its coordinates are what the direction is applied to.
        UnitInstance? force = await context.UnitInstances
            .Include(f => f.CampaignMap)
            .Include(f => f.Command.Units)
            .FirstOrDefaultAsync(f => f.Id == request.UnitInstanceId && f.GameId == request.GameId, cancelToken);

        ServiceResult<StepForceResult>? forceRefusal = ValidateForce(request, force);
        if (forceRefusal is not null)
        {
            return forceRefusal;
        }

        // ValidateForce has already established that the Force exists; the null-forgiving operator only tells the compiler so.
        List<UnitInstance> units = [.. force!.Command.Units.OrderBy(unit => unit.Id)];

        IReadOnlyDictionary<int, ForceMovementProfile> profilesByTemplateId = await GetMovementProfilesAsync(context, request.PlayerId, [.. units.Select(unit => unit.UnitTemplateId)], cancelToken);

        UnitInstance? uncompiledUnit = units.Find(unit => profilesByTemplateId.ContainsKey(unit.UnitTemplateId) == false);

        if (uncompiledUnit is not null)
        {
            // A Force cannot be spawned from an uncompiled template, so reaching here means the snapshot was removed out from under it.
            string error = $"{DescribeUnit(uncompiledUnit, templateName: "Unit")} has no compiled template, so its movement domain and allowance are unknown.";
            logger.LogError("Unit Instance Id {UnitInstanceId} has no compiled unit template.", uncompiledUnit.Id);
            return ServiceResult<StepForceResult>.Fail(error);
        }

        ForceMovementProfile forceProfile = profilesByTemplateId[force.UnitTemplateId];
        string forceName = ForceNaming.Describe(force.Command.Name, units.Count, forceProfile.TemplateName, forceProfile.LeadershipModel);

        // A Unit by itself goes by the Force's name. Among several, the player needs telling which one is at fault.
        List<SteppingUnit> steppingUnits =
        [
            .. units.Select(unit => (Unit: unit, Profile: profilesByTemplateId[unit.UnitTemplateId]))
                .Select(entry => new SteppingUnit(entry.Unit, entry.Profile, units.Count == 1 ? forceName : DescribeUnit(entry.Unit, entry.Profile.TemplateName)))
        ];

        ServiceResult<StepForceResult>? readinessRefusal = RefuseIfAnyUnitCannot(steppingUnits, GetReadinessRefusal);
        if (readinessRefusal is not null)
        {
            return readinessRefusal;
        }

        // The Turn id comes back with the verdict, because the step is recorded against it. The Round comes too, because a step that starts a Battle records the Round it began in.
        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "move your forces", cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return new ServiceResult<StepForceResult> { StatusCode = turnResult.StatusCode, Errors = turnResult.Errors };
        }

        (int playerTurnId, int roundNumber) = turnResult.SuccessValue;

        ServiceResult<IReadOnlyCollection<GameContext>> gameInfoResult = await mediator.Send(new GetGameContextRequest(request.GameId, request.PlayerId), cancelToken);

        if (gameInfoResult.HasSucceeded == false || gameInfoResult.SuccessValue is not { Count: > 0 })
        {
            const string error = "Error getting game info while trying to step a Force.";
            logger.LogWarning(error);
            return ServiceResult<StepForceResult>.Fail(gameInfoResult.Errors.Prepend(error));
        }

        GameContext gameInfo = gameInfoResult.SuccessValue!.First();

        var origin = new Coord(force.CampaignMap.XCoord, force.CampaignMap.YCoord);

        // The map may wrap, in which case stepping off one edge arrives at the other. Where it does not, there is simply no tile that way.
        if (!MapDirections.TryGetNeighbour(
                origin,
                request.Direction,
                gameInfo.MapWidth,
                gameInfo.MapHeight,
                gameInfo.HasHorizontalWrapping,
                gameInfo.HasVerticalWrapping,
                out Coord? destination))
        {
            string error = $"There is no tile {request.Direction} of {origin} — that is the edge of the map.";
            logger.LogInformation("{Error} Unit Instance Id {UnitInstanceId}.", error, request.UnitInstanceId);
            return ServiceResult<StepForceResult>.Fail(error);
        }

        CampaignMap? targetTile = await context.CampaignMaps
            .AsNoTracking()
            .Include(tile => tile.Biome)
            .Include(tile => tile.Geography)
            .FirstOrDefaultAsync(tile => tile.GameId == request.GameId
                    && tile.XCoord == destination!.X
                    && tile.YCoord == destination!.Y,
                cancelToken);

        if (targetTile is null)
        {
            // The coordinate is inside the map's declared bounds, so a missing row is a hole in the generated map rather than a player mistake.
            string error = $"Coordinate {destination} is not on the campaign map for Game Id {request.GameId}.";
            logger.LogWarning("{Error}", error);
            return ServiceResult<StepForceResult>.NotFound(error);
        }

        var target = new MovementTargetTile
        {
            XCoord = targetTile.XCoord,
            YCoord = targetTile.YCoord,
            GeographyType = targetTile.CampaignMapGeographyTypeId,
            GeographyName = targetTile.Geography.Name,
            GeographyMovementCost = targetTile.Geography.MovementCost,
            BiomeName = targetTile.Biome.Name,
            BiomeMovementCost = targetTile.Biome.MovementCost,
            BiomeIsWater = targetTile.Biome.IsWater,
            GeographyIsWater = targetTile.Geography.IsWater,
            BiomeIsTraversable = targetTile.Biome.IsTraversable,
            GeographyIsTraversable = targetTile.Geography.IsTraversable
        };

        // The rivers around the Force decide what the step crosses and follows, and the tile it is leaving decides whether a ship is putting out from a
        // river or sailing on open water. Everything either needs lies in the 3x3 block around the origin.
        (RiverEdges riverEdges, bool originIsWater) = await GetStepSurroundingsAsync(context, request.GameId, origin, gameInfo, cancelToken);

        (int deltaX, int deltaY) = MapDirections.GetDelta(request.Direction);

        var step = new MovementStep
        {
            Target = target,
            OriginIsWater = originIsWater,
            IsDiagonal = deltaX != 0 && deltaY != 0,
            Rivers = RiverMovementRules.Evaluate(riverEdges, request.Direction)
        };

        ServiceResult<StepForceResult>? terrainRefusal = RefuseIfAnyUnitCannot(steppingUnits, unit => GetEntryRefusal(unit, step));
        if (terrainRefusal is not null)
        {
            return terrainRefusal;
        }

        // The last of the refusals, and the only one that weighs what each Unit is still holding against the step standing in front of it.
        ServiceResult<StepForceResult>? strandingRefusal = RefuseIfAnyUnitCannot(steppingUnits, unit => GetStrandingRefusal(unit, step));
        if (strandingRefusal is not null)
        {
            return strandingRefusal;
        }

        // Who is already standing on the tile decides whether this is a move or an attack. Both reads come before anything is staged, so refusing here leaves nothing to undo.
        ServiceResult<StepForceResult>? battleRefusal = await ValidateNoBattleIsUnderWayAsync(context, request, force, forceName, targetTile.CampaignMapId, target, cancelToken);
        if (battleRefusal is not null)
        {
            return battleRefusal;
        }

        // Read before the step, so spotting an enemy only on arrival does not turn the move into an attack.
        IReadOnlyCollection<UnitInstance> defenders = await spottedForceReader.GetDefendersOnTileAsync(
            context,
            request.GameId,
            request.PlayerId,
            targetTile.CampaignMapId,
            cancelToken);

        // The entry gate in docs/design/units/unit-movement.md: entry is gated on having movement left at all, not on holding some proportion of the
        // tile's cost — GetReadinessRefusal settled that already, so no affordability check is left to make here. What remains is the payment: the
        // whole cost comes off and the balance is allowed to go negative, so a Force dives into expensive ground and waits the debt out rather
        // than the ground being permanently out of its reach.
        //
        // The position goes through the lifecycle writer rather than onto the Units directly - the property is init-only, so nothing else can set it. The writer stages the new tiles and the
        // Moved rows together, so the save below commits all or none. When it refuses, nothing has been staged, and the step is refused rather than made without a record.
        ServiceResult<int> moveResult = await forceLifecycleWriter.MoveAsync(context, units, targetTile.CampaignMapId, playerTurnId, cancelToken);

        if (moveResult.HasSucceeded == false)
        {
            string error = $"{forceName} could not be moved, because the step could not be recorded.";
            logger.LogWarning("{Error} Unit Instance Id {UnitInstanceId}. Errors: {Errors}", error, force.Id, string.Join("; ", moveResult.Errors));
            return ServiceResult<StepForceResult>.Fail(moveResult.Errors.Prepend(error));
        }

        foreach (SteppingUnit steppingUnit in steppingUnits)
        {
            steppingUnit.Unit.CampaignMovementRemaining -= ScaledAmount.FromDecimal(GetStepCost(steppingUnit, step)).RawValue;
        }

        force.Command.CampaignMapTileId = targetTile.CampaignMapId;

        // Rolled before either save below, so what the step spots commits with the step itself, stamped at the move's own sequence.
        var spottingStep = new SpottingStep(request.GameId, request.PlayerId, playerTurnId, roundNumber, moveResult.SuccessValue, MovedCommandId: force.CommandId, destination!);

        ServiceResult<IReadOnlyCollection<ObserverFieldOfView>> spottingResult = await spottingService.RollOnStepAsync(context, spottingStep, cancelToken);

        if (spottingResult.HasSucceeded == false)
        {
            string error = $"{forceName} could not be moved, because who saw the step could not be worked out.";
            logger.LogWarning("{Error} Unit Instance Id {UnitInstanceId}. Errors: {Errors}", error, force.Id, string.Join("; ", spottingResult.Errors));
            return ServiceResult<StepForceResult>.Fail(spottingResult.Errors.Prepend(error));
        }

        await mapResourceDiscoveryService.DiscoverOnStepAsync(
            context,
            request.GameId,
            request.PlayerId,
            roundNumber,
            [.. units.Select(unit => unit.Id)],
            spottingResult.SuccessValue!,
            cancelToken);

        // An attack pays for the step and moves onto the tile exactly as an ordinary step does; what differs is how it is saved.
        bool startedBattle = defenders.Count > 0;

        if (startedBattle)
        {
            // The engagement service saves, rather than this handler: the move and movement payment staged above are flushed inside the same transaction as the Battle, each Force's
            // starting battle tile and the history rows, so the Force is never standing on the tile without the Battle having begun, nor the Battle begun without it. On failure nothing
            // has been committed, and the context is thrown away with this handler.
            ServiceResult<int> battleResult = await battleEngagementService.CommenceAsync(
                context,
                new BattleEngagement
                {
                    GameId = request.GameId,
                    Attackers = units,
                    Defenders = defenders,
                    CampaignMapTileId = targetTile.CampaignMapId,
                    StepDirectionsByAttackerId = units.ToDictionary(unit => unit.Id, _ => request.Direction),
                    RoundNumber = roundNumber,
                    PlayerTurnId = playerTurnId
                },
                cancelToken);

            if (battleResult.HasSucceeded == false)
            {
                string error = $"{forceName} could not attack {target.Describe()}.";
                logger.LogWarning("{Error} Unit Instance Id {UnitInstanceId}. Errors: {Errors}", error, force.Id, string.Join("; ", battleResult.Errors));
                return ServiceResult<StepForceResult>.Fail(battleResult.Errors.Prepend(error));
            }

            logger.LogInformation(
                "Unit Instance Id {UnitInstanceId} attacked {DefenderCount} enemy Force(s) on ({TargetX}, {TargetY}), starting Battle Id {BattleId}.",
                force.Id,
                defenders.Count,
                target.XCoord,
                target.YCoord,
                battleResult.SuccessValue);
        }
        else
        {
            await context.SaveChangesAsync(cancelToken);
        }

        // A Command has as much movement left as whichever of its Units has least.
        SteppingUnit slowest = steppingUnits.MinBy(steppingUnit => steppingUnit.Unit.CampaignMovementRemaining)!;
        decimal stepCost = GetStepCost(slowest, step);

        logger.LogInformation(
            "Unit Instance Ids {UnitInstanceIds} stepped {Direction} from ({OriginX}, {OriginY}) to ({TargetX}, {TargetY}) for {Cost} movement points, leaving {Remaining}. "
            + "River crossed: {RiverCrossed}; river along: {RiverAlong}.",
            string.Join(", ", units.Select(unit => unit.Id)),
            request.Direction,
            origin.X,
            origin.Y,
            target.XCoord,
            target.YCoord,
            stepCost,
            ScaledAmount.FromRaw(slowest.Unit.CampaignMovementRemaining),
            step.Rivers.Crossed,
            step.Rivers.Along);

        IReadOnlyCollection<ObserverSight> observers = await GetRefreshedVisionAsync(request, cancelToken);

        return ServiceResult<StepForceResult>.Succeed(new StepForceResult
        {
            UnitInstanceId = force.Id,
            XCoord = target.XCoord,
            YCoord = target.YCoord,
            CampaignMovementRemaining = ScaledAmount.FromRaw(slowest.Unit.CampaignMovementRemaining).ToDecimal(),
            CampaignMovementPoints = ScaledAmount.FromRaw(slowest.Profile.CampaignMovementPoints).ToDecimal(),
            StepCost = stepCost,
            // What the rivers did to the price, as the difference from what the ground alone would have cost in the same mode. Worked out here rather than asked
            // of the strategy: the strategy already priced the step, and one subtraction says the same thing for every domain without another rule to keep in step.
            RiverMovementCost = stepCost - MovementStepRules.ApplyMovementMode(target.MovementCost, force.Command.MovementMode),
            StartedBattle = startedBattle,
            RiverCrossed = step.Rivers.Crossed,
            RiverAlong = step.Rivers.Along,
            Observers = observers
        });
    }

    /// <summary>
    /// Checks that the Force exists and is the caller's to order about.
    /// </summary>
    /// <returns><see langword="null"/> when it is; otherwise the failure to answer with.</returns>
    private ServiceResult<StepForceResult>? ValidateForce(StepForceRequest request, UnitInstance? force)
    {
        if (force is null)
        {
            string error = $"Unit Instance Id {request.UnitInstanceId} was not found for Game Id {request.GameId}.";
            logger.LogWarning("Unit Instance Id {UnitInstanceId} was not found for Game Id {GameId}.", request.UnitInstanceId, request.GameId);
            return ServiceResult<StepForceResult>.NotFound(error);
        }

        if (force.PlayerId != request.PlayerId)
        {
            // Forbidden rather than a plain failure: the Force exists and the caller simply has no business ordering it about.
            string error = $"Unit Instance Id {request.UnitInstanceId} does not belong to Player Id {request.PlayerId}.";
            logger.LogWarning("Unit Instance Id {UnitInstanceId} does not belong to Player Id {PlayerId}.", request.UnitInstanceId, request.PlayerId);
            return ServiceResult<StepForceResult>.Forbidden(error);
        }

        return null;
    }

    /// <summary>
    /// Refuses the whole step when any Unit gives a reason it cannot take it, naming every Unit that did.
    /// </summary>
    private static ServiceResult<StepForceResult>? RefuseIfAnyUnitCannot(IEnumerable<SteppingUnit> steppingUnits, Func<SteppingUnit, string?> getRefusal)
    {
        List<string> refusals = [.. steppingUnits.Select(getRefusal).OfType<string>()];

        return refusals.Count == 0 ? null : ServiceResult<StepForceResult>.Fail(refusals);
    }

    /// <summary>
    /// Checks everything about a Unit itself that would stop it moving at all, before any terrain is considered.
    /// </summary>
    /// <remarks>
    /// Ordered from the least to the most specific, so the player is told the most fundamental thing that is wrong rather than an incidental consequence of it.
    /// </remarks>
    /// <returns><see langword="null"/> when the Unit is able to move; otherwise the reason it is not.</returns>
    private string? GetReadinessRefusal(SteppingUnit steppingUnit)
    {
        UnitInstance unit = steppingUnit.Unit;

        if (unit.HealthyCount + unit.InjuredCount <= 0)
        {
            // TODO: If this happens, the Force and any orders it holds should be auto-deleted rather than left standing on the map.
            logger.LogWarning("Unit Instance Id {UnitInstanceId} has no remaining troops and cannot move.", unit.Id);
            return $"{steppingUnit.Description} has no troops left and cannot move.";
        }

        if (unit.BattleId is not null)
        {
            logger.LogWarning("Unit Instance Id {UnitInstanceId} is currently in battle and cannot take a campaign step.", unit.Id);
            return $"{steppingUnit.Description} is in battle and cannot move on the campaign map.";
        }

        if (unit.BuildingStructureInstanceId is not null)
        {
            logger.LogInformation("Unit Instance Id {UnitInstanceId} is building Structure Instance Id {StructureInstanceId} and cannot take a campaign step.",
                unit.Id, unit.BuildingStructureInstanceId);
            return $"{steppingUnit.Description} is building a settlement and cannot move.";
        }

        // Remaining movement is raw fixed-point, but "none left" is zero at any scale. This is the whole of the entry gate: a Force holding anything
        // at all may enter any tile its domain permits, however expensive, and a Force that is spent — or still in debt from an expensive crossing —
        // may enter nothing. Note that it is deliberately not the tile's cost being tested; that cost is paid, not required up front.
        if (unit.CampaignMovementRemaining <= 0)
        {
            logger.LogInformation("Unit Instance Id {UnitInstanceId} has no remaining movement points.", unit.Id);
            return $"{steppingUnit.Description} has no movement points left this turn.";
        }

        return null;
    }

    /// <summary>
    /// Refuses a step onto a tile where a Battle is already being fought.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A stop-gap. The intent is that the Force joins the Battle instead - reinforcing its own side if its Player is already fighting there, or entering as a new side on the edge matching its
    /// step if not. Until that is built, refusing keeps the tile to the one Battle the unique index on <c>battle.Battle</c> allows, rather than letting a Force walk into the middle of a fight
    /// untouched by it.
    /// </para>
    /// </remarks>
    /// <returns><see langword="null"/> when no Battle is under way on the tile; otherwise the failure to answer with.</returns>
    private async Task<ServiceResult<StepForceResult>?> ValidateNoBattleIsUnderWayAsync(
        AscendantEmpireContext context,
        StepForceRequest request,
        UnitInstance force,
        string forceName,
        int targetTileId,
        MovementTargetTile target,
        CancellationToken cancelToken)
    {
        bool battleUnderWay = await context.Battles
            .AsNoTracking()
            .AnyAsync(battle => battle.GameId == request.GameId && battle.CampaignMapTileId == targetTileId && battle.ConcludedAtRoundNumber == null, cancelToken);

        if (!battleUnderWay)
        {
            return null;
        }

        // TODO COMM-4: Join the Battle through IBattleLifecycleWriter.JoinAsync rather than refusing the step. A Player already fighting there reinforces their side; one allied with neither
        // side enters as a new one, placed on the battle map edge matching their step direction.
        string error = $"A battle is already under way on {target.Describe()}, so {forceName} cannot enter it yet.";
        logger.LogInformation("Unit Instance Id {UnitInstanceId} refused entry to {Tile}: a Battle is already under way there.", force.Id, target.Describe());

        return ServiceResult<StepForceResult>.Fail(error);
    }

    /// <summary>
    /// Checks that the target tile can be entered at all, and that this Unit's movement domain permits this step onto it, rivers included.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The decision itself belongs to <see cref="MovementStepRules"/>. It agrees with <see cref="MovementEntryRules"/>, which the fog-of-war read asks, on
    /// everything about the tile, and differs only where the step's shape matters: a Land Force refused a Large river, or a ship sailing up one onto land.
    /// Only the wording and logging are this handler's.
    /// </para>
    /// </remarks>
    /// <returns><see langword="null"/> when the Unit may take the step; otherwise the reason it may not.</returns>
    private string? GetEntryRefusal(SteppingUnit steppingUnit, MovementStep step)
    {
        MovementEntryRefusal? refusal = MovementStepRules.GetStepRefusal(
            movementDomainStrategies,
            steppingUnit.Profile.MovementDomain,
            step with { UnitTagCodes = steppingUnit.Profile.TagCodes });

        if (refusal is null)
        {
            return null;
        }

        if (refusal.IsRuleFault)
        {
            logger.LogError("{Error} Unit Instance Id {UnitInstanceId}.", refusal.Reason, steppingUnit.Unit.Id);
        }
        else
        {
            // The message never names the tile, so the log carries the description instead.
            logger.LogInformation("Unit Instance Id {UnitInstanceId} refused entry to {Tile}: {Refusal}", steppingUnit.Unit.Id, step.Target.Describe(), refusal.Reason);
        }

        return $"{steppingUnit.Description}: {refusal.Reason}";
    }

    /// <summary>
    /// What the step costs a Unit: the tile's cost, adjusted for any river crossed or followed as its domain sees it, then for its Command's Movement Mode.
    /// </summary>
    /// <remarks>The stranding check and the payment both ask here, so the guard can never be weighing a different price from the one charged.</remarks>
    private decimal GetStepCost(SteppingUnit steppingUnit, MovementStep step)
    {
        decimal cost = MovementStepRules.GetStepCost(
            movementDomainStrategies,
            steppingUnit.Profile.MovementDomain,
            step with { UnitTagCodes = steppingUnit.Profile.TagCodes });

        return MovementStepRules.ApplyMovementMode(cost, steppingUnit.Unit.Command.MovementMode);
    }

    /// <summary>
    /// Refuses a step that would leave a Unit standing on the target tile for longer than <see cref="_MAX_STRANDED_TURNS"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Kept here, alongside the movement points it depends on, and deliberately <b>not</b> folded into <see cref="MovementEntryRules"/>. That class
    /// is shared with the fog-of-war read, which asks it what a blinded Observer could never have walked onto; a rule that varied with how much
    /// movement a Force happened to be holding would make revealed terrain appear and disappear from the map as the Force tired.
    /// </para>
    /// <para>The refusal quotes the count rather than the arithmetic behind it, because the count is the thing the player is being asked to weigh.</para>
    /// </remarks>
    /// <returns><see langword="null"/> when the step is within the limit; otherwise the reason it is refused.</returns>
    private string? GetStrandingRefusal(SteppingUnit steppingUnit, MovementStep step)
    {
        (UnitInstance unit, ForceMovementProfile profile, string description) = steppingUnit;

        int turnsHeld = MovementTargetTile.TurnsHeld(GetStepCost(steppingUnit, step), profile.CampaignMovementPoints, unit.CampaignMovementRemaining);

        if (turnsHeld <= _MAX_STRANDED_TURNS)
        {
            return null;
        }

        logger.LogInformation(
            "Unit Instance Id {UnitInstanceId} refused entry to {Tile}: it would be held there for {TurnsHeld} turns on an allowance of {Allowance} "
            + "with {Remaining} remaining.",
            unit.Id,
            step.Target.Describe(),
            turnsHeld,
            ScaledAmount.FromRaw(profile.CampaignMovementPoints),
            ScaledAmount.FromRaw(unit.CampaignMovementRemaining));

        return $"{description} would be held on {step.Target.Describe()} for {turnsHeld} turns, and no step may cost more than {_MAX_STRANDED_TURNS}.";
    }

    /// <summary>
    /// Reads what a step needs to know about the ground around the Force: the river edges of the 3x3 block around it, and whether the tile it is leaving
    /// is water.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One projected, untracked query. The block is fetched as every combination of its (up to) three columns and three rows, which is exactly the block
    /// even where the map wraps, because the wrapped coordinates come from <see cref="MapDirections.GetNeighbours"/>.
    /// </para>
    /// <para>
    /// The origin's water-ness goes through <see cref="CampaignTileTerrain"/>, the same rule the target tile uses, so a ship putting back out from a river
    /// and a ship on open sea are told apart by the rule everything else uses.
    /// </para>
    /// </remarks>
    private static async Task<(RiverEdges RiverEdges, bool OriginIsWater)> GetStepSurroundingsAsync(
        AscendantEmpireContext context,
        int gameId,
        Coord origin,
        GameContext gameInfo,
        CancellationToken cancelToken)
    {
        IReadOnlyCollection<Coord> neighbours = MapDirections.GetNeighbours(
            origin,
            gameInfo.MapWidth,
            gameInfo.MapHeight,
            gameInfo.HasHorizontalWrapping,
            gameInfo.HasVerticalWrapping);

        List<int> columns = [.. neighbours.Select(coord => coord.X).Append(origin.X).Distinct()];
        List<int> rows = [.. neighbours.Select(coord => coord.Y).Append(origin.Y).Distinct()];

        var tiles = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == gameId && columns.Contains(tile.XCoord) && rows.Contains(tile.YCoord))
            .Select(tile => new
            {
                tile.XCoord,
                tile.YCoord,
                tile.SouthRiver,
                tile.EastRiver,
                BiomeIsWater = tile.Biome.IsWater,
                GeographyIsWater = tile.Geography.IsWater
            })
            .ToListAsync(cancelToken);

        Dictionary<Coord, TileRiverEdges> edgesByCoord = tiles.ToDictionary(
            tile => new Coord(tile.XCoord, tile.YCoord),
            tile => new TileRiverEdges(tile.SouthRiver, tile.EastRiver));

        var originTile = tiles.SingleOrDefault(tile => tile.XCoord == origin.X && tile.YCoord == origin.Y);

        // The Force is standing on the origin, so it has a row. Were it somehow missing, treating it as land is the conservative reading: a ship is then
        // held to the stricter river rules rather than being let out onto land.
        bool originIsWater = originTile is not null && CampaignTileTerrain.IsWater(originTile.BiomeIsWater, originTile.GeographyIsWater);

        RiverEdges riverEdges = RiverEdges.Create(
            origin,
            edgesByCoord,
            gameInfo.MapWidth,
            gameInfo.MapHeight,
            gameInfo.HasHorizontalWrapping,
            gameInfo.HasVerticalWrapping);

        return (riverEdges, originIsWater);
    }

    /// <summary>
    /// Re-runs the fog-of-war read so the step's response carries what the player can now see.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is the same read the map endpoint serves, which is the point: it already records newly seen tiles against the player's own map and
    /// returns the observed tiles with whatever is standing on them, so the step needs no vision code of its own and the two paths cannot drift.
    /// </para>
    /// <para>
    /// It covers every observer the player owns rather than only the Force that moved, because a step can also uncover ground that a neighbouring
    /// Force was already looking towards. It runs after the save, so the tile the Force left comes back showing it gone.
    /// </para>
    /// <para>
    /// A failure here is logged and swallowed: the step itself has already been committed, so answering with an error would tell the player their
    /// move failed when it did not. They lose the terrain update until the next map read, and nothing worse.
    /// </para>
    /// </remarks>
    private async Task<IReadOnlyCollection<ObserverSight>> GetRefreshedVisionAsync(StepForceRequest request, CancellationToken cancelToken)
    {
        ServiceResult<IReadOnlyCollection<ObserverSight>> visionResult = await mediator.Send(
            new GetPlayerCampaignMapRequest(request.GameId, request.PlayerId, LoadWholeMap: false),
            cancelToken);

        if (visionResult.HasSucceeded == false || visionResult.SuccessValue is null)
        {
            logger.LogWarning(
                "The Force step for Unit Instance Id {UnitInstanceId} was applied, but refreshing the Player's view of the map failed: {Errors}",
                request.UnitInstanceId,
                string.Join("; ", visionResult.Errors));

            return [];
        }

        return visionResult.SuccessValue;
    }

    /// <summary>
    /// Reads what movement needs from each template: which terrain it can cross, how far it can go in a turn, and what to call it.
    /// </summary>
    /// <remarks>
    /// Projected rather than loaded as an entity, and queried on its own rather than included alongside the Force. <see cref="CompiledUnitTemplate"/>
    /// owns EF complex types for its damage and resistance profiles, and materialising the entity drags those into the query shape — which is both
    /// wasted work here and, as <c>docs/testing.md</c> records, something the in-memory provider cannot do at all. Selecting only scalars keeps the read
    /// cheap and keeps this handler testable without a container.
    /// </remarks>
    private static async Task<IReadOnlyDictionary<int, ForceMovementProfile>> GetMovementProfilesAsync(
        AscendantEmpireContext context,
        int playerId,
        IReadOnlyCollection<int> unitTemplateIds,
        CancellationToken cancelToken)
    {
        bool hasDiscoveredSwimming = await SwimmingRules.HasDiscoveredSwimmingAsync(context, playerId, cancelToken);

        return await context.CompiledUnitTemplates
            .AsNoTracking()
            .Where(compiled => unitTemplateIds.Contains(compiled.UnitTemplateId))
            .Select(compiled => new
            {
                compiled.UnitTemplateId,
                compiled.MovementDomain,
                compiled.CampaignMovementPoints,
                compiled.DisplayName,
                LeadershipModel = compiled.OrganisationTag == null ? null : compiled.OrganisationTag.LeadershipModel,
                TagCodes = compiled.Capabilities.Select(capability => capability.TagCode).ToList()
            })
            .ToDictionaryAsync(
                row => row.UnitTemplateId,
                row => new ForceMovementProfile(
                    row.MovementDomain,
                    row.CampaignMovementPoints,
                    row.DisplayName,
                    row.LeadershipModel,
                    SwimmingRules.AddLearnedTags(row.TagCodes, hasDiscoveredSwimming)),
                cancelToken);
    }

    /// <summary>
    /// Names one Unit for a player-facing message. An unnamed Unit goes by its template.
    /// </summary>
    internal static string DescribeUnit(UnitInstance unit, string templateName)
    {
        return string.IsNullOrWhiteSpace(unit.Name) ? $"{templateName} #{unit.Id}" : unit.Name;
    }

    /// <summary>
    /// A Unit taking the step, with what its template says about how it moves.
    /// </summary>
    /// <param name="Description">What a refusal calls it.</param>
    private sealed record SteppingUnit(UnitInstance Unit, ForceMovementProfile Profile, string Description);

    /// <summary>
    /// What a Force's compiled template says about how it moves.
    /// </summary>
    /// <param name="MovementDomain">Which terrain it can cross, and so which movement strategy judges its steps.</param>
    /// <param name="CampaignMovementPoints">Its full allowance for a turn, raw on the Scale 1,000 convention.</param>
    /// <param name="TemplateName">The template's display name.</param>
    /// <param name="LeadershipModel">How its organisation is led, which decides how a Force of one Unit is named.</param>
    /// <param name="TagCodes">Its compiled capabilities, plus what its Player has learned.</param>
    private sealed record ForceMovementProfile(
        DomainType MovementDomain,
        long CampaignMovementPoints,
        string TemplateName,
        LeadershipModel? LeadershipModel,
        IReadOnlyCollection<string> TagCodes);
}
