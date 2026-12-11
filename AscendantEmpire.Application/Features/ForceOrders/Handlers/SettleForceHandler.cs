using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.ForceOrders.Classes;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.ForceOrders.SettleForce;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to found a settlement where a Force stands, out of that Force.
/// </summary>
/// <remarks>
/// <para>
/// Deliberately not a <c>ForceOrder</c>; <i>construction</i> occurs across Turns, and that lives on the Structure, not an order.
/// </para>
/// </remarks>
public record SettleForceRequest(
    int GameId,
    int PlayerId,
    int UnitInstanceId,
    SettlementTier Tier,
    string? Name
) : IRequest<ServiceResult<SettleForceResult>>;

internal class SettleForceRequestValidator : Validator<SettleForceRequest>
{
    public SettleForceRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.UnitInstanceId)
            .GreaterThan(0).WithMessage("Unit Instance Id is required.");

        RuleFor(x => x.Tier)
            .IsInEnum().WithMessage("Tier must be a settlement tier.");

        // Only for a tier the player names. A camp is not one, and the handler has already dropped anything sent for it, so there is nothing here to judge.
        //
        // Trimmed before this runs, so a name of nothing but spaces is caught by the first rule rather than passing it and failing the second.
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("A settlement name is required.")
            .MaximumLength(Settlement.NAME_MAX_LENGTH)
                .WithMessage($"A settlement name can be at most {Settlement.NAME_MAX_LENGTH} characters.")
            .When(x => SettlementTierRules.For(x.Tier)?.IsNamed == true);
    }
}

internal class SettleForceHandler(
    ILogger<SettleForceHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ICampaignTurnService campaignTurnService,
    IForceContextActionService contextActionService,
    IForceLifecycleWriter forceLifecycleWriter,
    IStructureLifecycleWriter structureLifecycleWriter,
    IAssetBankProvisioningService assetBankProvisioningService,
    ICampParentResolver campParentResolver,
    IAssetNetworkConnectivityService connectivityService
) : IRequestHandler<SettleForceRequest, ServiceResult<SettleForceResult>>
{
    public async Task<ServiceResult<SettleForceResult>> Handle(SettleForceRequest request, CancellationToken cancelToken)
    {
        // Null for a tier that carries no name, whatever the client sent, so a camp cannot be made to hold one by a request that ignores the rule.
        //
        // Trimmed before validation so the length rule judges what will actually be stored, and so the uniqueness index cannot be sidestepped with a trailing space.
        string? name = SettlementTierRules.For(request.Tier)?.IsNamed == true
            ? request.Name?.Trim() ?? string.Empty
            : null;

        SettleForceRequest trimmedRequest = request with { Name = name };

        var validator = new SettleForceRequestValidator();
        ValidationResult validationResult = validator.Validate(trimmedRequest);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(SettleForceRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<SettleForceResult>.Fail(errors.Prepend(error));
        }

        SettlementTierDefinition? tierDefinition = SettlementTierRules.For(request.Tier);

        if (tierDefinition is null)
        {
            string error = $"A {request.Tier} cannot be founded directly; only {string.Join(" and ", SettlementTierRules.FoundableTiers)} can.";
            logger.LogWarning("Player Id {PlayerId} tried to found a {Tier}, which is not a foundable tier.", request.PlayerId, request.Tier);

            return ServiceResult<SettleForceResult>.Fail(error);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Tracked: the Force is reduced or linked as the builder in place. Its tile comes with it, for the coordinates on the response.
        UnitInstance? force = await context.UnitInstances
            .Include(f => f.CampaignMap)
            .FirstOrDefaultAsync(f => f.Id == request.UnitInstanceId && f.GameId == request.GameId, cancelToken);

        if (force is null)
        {
            string error = $"Unit Instance Id {request.UnitInstanceId} is not in this game.";
            logger.LogWarning("Unit Instance Id {UnitInstanceId} was not found in Game Id {GameId}.", request.UnitInstanceId, request.GameId);

            return ServiceResult<SettleForceResult>.NotFound(error);
        }

        if (force.PlayerId != request.PlayerId)
        {
            string error = $"Unit Instance Id {request.UnitInstanceId} does not belong to you.";
            logger.LogWarning("Player Id {PlayerId} tried to settle Unit Instance Id {UnitInstanceId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, request.UnitInstanceId, force.PlayerId);

            return ServiceResult<SettleForceResult>.Forbidden(error);
        }

        (int playerTurnId, int roundNumber, ServiceResult<SettleForceResult>? turnRefusal) = await ValidateItIsThisPlayersTurnAsync(request, cancelToken);

        if (turnRefusal is not null)
        {
            return turnRefusal;
        }

        // The rules themselves, re-run.
        ServiceResult<ForceActionAvailability> availabilityResult = await contextActionService.EvaluateActionAsync(
            request.GameId,
            request.PlayerId,
            [request.UnitInstanceId],
            tierDefinition.ActionType,
            cancelToken);

        if (availabilityResult.HasSucceeded == false || availabilityResult.SuccessValue is null)
        {
            const string error = "The settle order could not be judged against the force's current situation.";
            logger.LogWarning("Could not evaluate {ActionType} for Unit Instance Id {UnitInstanceId}: {Errors}",
                tierDefinition.ActionType, request.UnitInstanceId, string.Join("; ", availabilityResult.Errors));

            return ServiceResult<SettleForceResult>.Fail(availabilityResult.Errors.Prepend(error));
        }

        ForceActionAvailability availability = availabilityResult.SuccessValue;

        if (availability.IsEnabled == false)
        {
            // The strategy's own wording, which is already written to be shown to the player as it stands.
            logger.LogInformation("Refused {ActionType} for Unit Instance Id {UnitInstanceId}: {Reasons}",
                tierDefinition.ActionType, request.UnitInstanceId, string.Join("; ", availability.DisabledReasons));

            return ServiceResult<SettleForceResult>.Fail(availability.DisabledReasons);
        }

        Structure? structureKind = await context.Structures
            .FirstOrDefaultAsync(s => s.Code == tierDefinition.StructureCode, cancelToken);

        if (structureKind is null)
        {
            // The catalogue is seeded rather than migrated, so a database nobody has seeded reaches here. That is a configuration fault, not a player mistake.
            string error = $"The '{tierDefinition.StructureCode}' structure is not in the catalogue, so a {request.Tier} cannot be founded. Seed the Structures catalogue.";
            logger.LogError("Structure code '{StructureCode}' is missing from the catalogue, so a {Tier} could not be founded.", tierDefinition.StructureCode, request.Tier);

            return ServiceResult<SettleForceResult>.Fail(error);
        }

        // Case-insensitive to match the unique index.
        bool nameTaken = name is not null
            && await context.Settlements.AnyAsync(s => s.GameId == request.GameId && s.Name == name, cancelToken);

        if (nameTaken)
        {
            string error = $"There is already a settlement called '{name}'.";
            logger.LogInformation("Player Id {PlayerId} tried to found a settlement named '{Name}', which is taken in Game Id {GameId}.",
                request.PlayerId, name, request.GameId);

            return ServiceResult<SettleForceResult>.Fail(error);
        }

        return await FoundAsync(context, request, force, tierDefinition, structureKind, playerTurnId, roundNumber, name, cancelToken);
    }

    /// <summary>
    /// Performs the founding itself, once every refusal has been ruled out.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One transaction, because a half-done founding is worse than none: the tile's existing Primary structure razed, the builder set up, the new Structure founded, and
    /// the Settlement written.
    /// </para>
    /// <para>
    /// The transaction is opened <b>here</b> rather than left to <c>FoundAsync</c>, which opens its own when the caller has none, so the razing and the builder are part of
    /// the same unit of work as the founding.
    /// </para>
    /// <para>
    /// <b>The settlers stay on the map as the builder</b>, linked through <see cref="UnitInstance.BuildingStructureInstanceId"/>, until the Structure is finished; then they
    /// become the Settlement's population and are removed - see <c>BuildingStructure</c>. Until then the Settlement holds nobody, so nobody is counted twice. A tier that
    /// splits from its founder - a camp - takes only its minimum off a Force at least twice that size, as a new builder Force, and leaves the rest free. Every other
    /// founding makes the whole Force the builder, with its standing orders cleared because a builder takes none.
    /// </para>
    /// </remarks>
    private async Task<ServiceResult<SettleForceResult>> FoundAsync(
        AscendantEmpireContext context,
        SettleForceRequest request,
        UnitInstance force,
        SettlementTierDefinition tierDefinition,
        Structure structureKind,
        int playerTurnId,
        int roundNumber,
        string? name,
        CancellationToken cancelToken)
    {
        int tileId = force.CampaignMapTileId;
        int totalStrength = force.HealthyCount + force.InjuredCount;

        // Whether the founders split off or the whole Force becomes the Settlement. The threshold is the tier's, so the rule and the amount taken stay one fact.
        bool founderSurvives = tierDefinition.WouldSurviveFounding(totalStrength);
        int settlerCount = founderSurvives ? tierDefinition.MinimumTroops : totalStrength;

        // The healthy among the settlers, who are the ones who will raise the camp. Taken from the healthy first, so a column does not found a camp out of its wounded
        // and keep the able-bodied; what is left over of the draft comes from the injured.
        int settlerHealthy = Math.Min(force.HealthyCount, settlerCount);

        // The opening rate, for the response's estimate. BuildingStructure recalculates it from the builder at the end of every Turn.
        //
        // Scalars only off the compiled template, which is what keeps the handler's own query off the EF complex types it owns - see docs/testing.md.
        ForceConstructionProfile? constructionProfile = await context.CompiledUnitTemplates
            .AsNoTracking()
            .Where(compiled => compiled.UnitTemplateId == force.UnitTemplateId)
            .Select(compiled => new ForceConstructionProfile(compiled.Power, compiled.CampaignMovementPoints))
            .FirstOrDefaultAsync(cancelToken);

        if (constructionProfile is null)
        {
            // A Force cannot be spawned from an uncompiled template, so reaching here means the snapshot was removed out from under it.
            string error = $"Unit Instance Id {force.Id} has no compiled template, so how fast it would build is unknown.";
            logger.LogError("Unit Instance Id {UnitInstanceId} has no compiled unit template, so a {Tier} could not be founded.", force.Id, request.Tier);

            return ServiceResult<SettleForceResult>.Fail(error);
        }

        long buildPointsPerTurn = ConstructionRateCalculator.CalculateBuildPointsPerTurn(
            bodyPowerRaw: constructionProfile.PowerRaw,
            healthyCount: settlerHealthy,
            campaignMovementRemainingRaw: force.CampaignMovementRemaining,
            campaignMovementPointsRaw: constructionProfile.CampaignMovementPointsRaw);

        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancelToken);

        // A tile holds at most one Primary structure, and the settlement wants that slot. Replacing it silently is the agreed behaviour for now; a confirmation before
        // destroying somebody's watch tower is a follow-up.
        //
        // Razing rather than deleting, so the displaced structure keeps its history and is reported to anyone who watched it go.
        StructureInstance? displaced = await context.StructureInstances
            .FirstOrDefaultAsync(
                s => s.CampaignMapTileId == tileId
                  && s.BattleMapTileId == null
                  && s.SlotType == TileSlotType.Primary
                  && s.RemovedOnTurnId == null,
                cancelToken);

        if (displaced is not null)
        {
            ServiceResultBase razeResult = await structureLifecycleWriter.RazeAsync(context, displaced, playerTurnId, cancelToken);

            if (razeResult.HasSucceeded == false)
            {
                const string error = "The structure already standing on this tile could not be cleared.";
                logger.LogWarning("Could not raze Structure Instance Id {StructureInstanceId} to make room for a settlement: {Errors}",
                    displaced.Id, string.Join("; ", razeResult.Errors));

                return ServiceResult<SettleForceResult>.Fail(razeResult.Errors.Prepend(error));
            }

            // A razed site never finishes, so a Force still linked to it would be locked out of orders for good.
            UnitInstance? displacedBuilder = await context.UnitInstances.FirstOrDefaultAsync(u => u.BuildingStructureInstanceId == displaced.Id, cancelToken);

            if (displacedBuilder is not null)
            {
                displacedBuilder.BuildingStructureInstanceId = null;
            }
        }

        if (founderSurvives)
        {
            // The settlers are taken off the Force rather than the Force being ended, so its standing orders are left alone: it is still here and may still have
            // somewhere to be. Written straight onto the tracked entity, the way StarvationUnderfedForceResolver writes casualties.
            force.HealthyCount -= settlerHealthy;
            force.InjuredCount -= settlerCount - settlerHealthy;
        }
        else
        {
            await ForceOrderClearance.ClearAsync(context, force.Id, cancelToken);
        }

        var structure = new StructureInstance
        {
            GameId = request.GameId,
            CampaignMapTileId = tileId,
            BattleMapTileId = null,
            StructureId = structureKind.Id,
            // The writer measures the progress below against this kind's total, so it is handed the kind rather than left to load it. Tracked by this context already,
            // so setting the navigation attaches nothing new.
            Structure = structureKind,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = request.PlayerId,
            // Founding starts construction; it does not finish it. The BuildingStructure end-of-Turn process takes it from here, at this rate.
            BuildPointsProgress = 0,
            BuildPointsPerTurn = buildPointsPerTurn
        };

        // Saves, unlike the other writer methods, because the history row needs the new Structure's id. That save flushes the razing and the destruction above with it.
        ServiceResultBase foundResult = await structureLifecycleWriter.FoundAsync(context, structure, playerTurnId, cancelToken);

        if (foundResult.HasSucceeded == false)
        {
            const string error = "The settlement's structure could not be founded.";
            logger.LogWarning("Could not found a structure for a {Tier} on Campaign Map Tile Id {TileId}: {Errors}",
                request.Tier, tileId, string.Join("; ", foundResult.Errors));

            return ServiceResult<SettleForceResult>.Fail(foundResult.Errors.Prepend(error));
        }

        ServiceResultBase builderResult = await SetUpBuilderAsync(context, force, structure.Id, founderSurvives, settlerCount, settlerHealthy, playerTurnId, cancelToken);

        if (builderResult.HasSucceeded == false)
        {
            const string error = "The settlers could not be set to building, so no settlement was founded.";
            logger.LogWarning("Could not set up the builder for a {Tier} from Unit Instance Id {UnitInstanceId}: {Errors}",
                request.Tier, force.Id, string.Join("; ", builderResult.Errors));

            return ServiceResult<SettleForceResult>.Fail(builderResult.Errors.Prepend(error));
        }

        var settlement = new Settlement
        {
            GameId = request.GameId,
            StructureInstanceId = structure.Id,
            FoundingPlayerId = request.PlayerId,
            Name = name,
            Tier = request.Tier,
            // Nobody lives here until it is built: the settlers are still the builder. BuildingStructure moves them in on completion.
            Population = 0,
            FoundedOnRoundNumber = roundNumber,
            FoundedOnTurnId = playerTurnId
        };

        context.Settlements.Add(settlement);

        // The bank the Settlement is born with, staged on this context so it is written by the save below and inside this transaction.
        // Whatever its tier: a camp banks for itself too, and comes to share a village's stock through a shared NetworkKey rather than by having no bank here.
        ServiceResultBase bankResult = await assetBankProvisioningService.ProvisionForNewSettlementAsync(context, request.PlayerId, settlement, cancelToken);

        if (bankResult.HasSucceeded == false)
        {
            const string error = "The settlement's asset bank could not be created, so no settlement was founded.";
            logger.LogWarning("Could not provision an asset bank for a {Tier} founded by Player Id {PlayerId}: {Errors}",
                request.Tier, request.PlayerId, string.Join("; ", bankResult.Errors));

            return ServiceResult<SettleForceResult>.Fail(bankResult.Errors.Prepend(error));
        }

        // Which Settlement this camp will deliver its production to each Turn, decided once here and then stored - see ICampParentResolver. Only a camp carries a parent, and
        // this branch is the only thing that knows the tier, so the resolver is simply not asked for any other one. Staged before the save below, so a founding that rolls
        // back takes the designation with it. A null answer is the ordinary first camp of a Game, with nothing yet to feed.
        if (settlement.Tier == SettlementTier.Camp)
        {
            ServiceResult<int?> parentResult = await campParentResolver.ResolveAsync(context, request.GameId, request.PlayerId, structure.Id, cancelToken);

            if (parentResult.HasSucceeded == false)
            {
                const string error = "The camp could not be given a settlement to feed, so no settlement was founded.";
                logger.LogWarning("Could not resolve a parent settlement for a camp founded by Player Id {PlayerId}: {Errors}",
                    request.PlayerId, string.Join("; ", parentResult.Errors));

                return ServiceResult<SettleForceResult>.Fail(parentResult.Errors.Prepend(error));
            }

            settlement.ParentSettlementId = parentResult.SuccessValue;
        }

        await context.SaveChangesAsync(cancelToken);

        // The bank is born into a network of its own, so a camp that has just been designated is not yet in its parent's network. The recompute is what joins it, and it
        // reads ownership and designations from the database - hence after the save, and inside the same transaction, the order IAssetBankConquestService establishes.
        ServiceResultBase reKeyResult = await connectivityService.RecomputeForPlayerAsync(context, request.PlayerId, cancelToken);

        if (reKeyResult.HasSucceeded == false)
        {
            const string error = "The settlement's asset network could not be recomputed, so no settlement was founded.";
            logger.LogWarning("Could not recompute asset networks for Player Id {PlayerId} after founding a {Tier}: {Errors}",
                request.PlayerId, request.Tier, string.Join("; ", reKeyResult.Errors));

            return ServiceResult<SettleForceResult>.Fail(reKeyResult.Errors.Prepend(error));
        }

        await context.SaveChangesAsync(cancelToken);
        await transaction.CommitAsync(cancelToken);

        logger.LogInformation(
            "Player Id {PlayerId} founded {Tier} '{Name}' (Settlement Id {SettlementId}) on Campaign Map Tile Id {TileId} with {SettlerCount} settlers, {FounderOutcome} Unit Instance Id {UnitInstanceId}.",
            request.PlayerId, request.Tier, name, settlement.Id, tileId, settlerCount,
            founderSurvives ? "split from" : "keeping", force.Id);

        return ServiceResult<SettleForceResult>.Succeed(new SettleForceResult
        {
            SettlementId = settlement.Id,
            StructureInstanceId = structure.Id,
            Name = name,
            Tier = request.Tier,
            SettlerCount = settlerCount,
            XCoord = force.CampaignMap.XCoord,
            YCoord = force.CampaignMap.YCoord,
            // Always 0 here, and derived rather than restated so it cannot drift from what the Structure actually carries.
            CompletionPercent = structureKind.BuildPointsRequired <= 0
                ? 0
                : 100d * structure.BuildPointsProgress / structureKind.BuildPointsRequired,
            TurnsToComplete = EstimateTurnsToComplete(structureKind.BuildPointsRequired, buildPointsPerTurn, constructionProfile, settlerHealthy)
        });
    }

    /// <summary>
    /// What a Force's compiled template says about how fast it builds.
    /// </summary>
    /// <remarks>Both raw Scale-1,000, as <c>ConstructionRateCalculator</c> wants them.</remarks>
    private sealed record ForceConstructionProfile(long PowerRaw, long CampaignMovementPointsRaw);

    /// <summary>
    /// How many Turns the construction process will take, if the builder stays as it is.
    /// </summary>
    /// <remarks>
    /// The founding Turn is built at the opening rate, which reflects the movement already spent; every Turn after it the builder stands still and builds at its full
    /// rate, because <c>BuildingStructure</c> recalculates it. Casualties or starvation later on can still make it slower than quoted.
    /// </remarks>
    private static int EstimateTurnsToComplete(long buildPointsRequired, long openingRate, ForceConstructionProfile profile, int settlerHealthy)
    {
        if (buildPointsRequired <= openingRate)
        {
            return 1;
        }

        long fullRate = ConstructionRateCalculator.CalculateBuildPointsPerTurn(
            bodyPowerRaw: profile.PowerRaw,
            healthyCount: settlerHealthy,
            campaignMovementRemainingRaw: profile.CampaignMovementPointsRaw,
            campaignMovementPointsRaw: profile.CampaignMovementPointsRaw);

        return 1 + ConstructionRateCalculator.CalculateTurnsToComplete(buildPointsRequired - openingRate, fullRate);
    }

    /// <summary>
    /// Links the settlers to the Structure they will build: the founder itself, or a new Force split from it.
    /// </summary>
    /// <remarks>
    /// The split-off builder takes the founder's movement, so it builds this Turn with what the founder had - the same input the opening rate was worked out from.
    /// </remarks>
    private async Task<ServiceResultBase> SetUpBuilderAsync(
        AscendantEmpireContext context,
        UnitInstance founder,
        int structureInstanceId,
        bool founderSurvives,
        int settlerCount,
        int settlerHealthy,
        int playerTurnId,
        CancellationToken cancelToken)
    {
        if (!founderSurvives)
        {
            founder.BuildingStructureInstanceId = structureInstanceId;

            return ServiceResultBase.Succeed();
        }

        var builder = new UnitInstance
        {
            GameId = founder.GameId,
            PlayerId = founder.PlayerId,
            CampaignMapTileId = founder.CampaignMapTileId,
            UnitTemplateId = founder.UnitTemplateId,
            InitialStrength = settlerCount,
            HealthyCount = settlerHealthy,
            InjuredCount = settlerCount - settlerHealthy,
            CampaignMovementRemaining = founder.CampaignMovementRemaining,
            CampaignMovementReplenishedOnRound = founder.CampaignMovementReplenishedOnRound,
            Name = null,
            CommandId = null,
            BuildingStructureInstanceId = structureInstanceId
        };

        return await forceLifecycleWriter.CreateAsync(context, [builder], playerTurnId, cancelToken);
    }

    /// <summary>
    /// Refuses the order unless it is this Player's Turn, and hands back the Turn and Round to stamp the founding with.
    /// </summary>
    /// <remarks>
    /// The same gate <c>StepForceHandler</c> applies, and for the same reason: the toolbar does not check whose Turn it is, so the write path has to. See open question 1 in
    /// <c>docs/design/units/force-context-action-toolbar.md</c>.
    /// </remarks>
    private async Task<(int PlayerTurnId, int RoundNumber, ServiceResult<SettleForceResult>? Refusal)> ValidateItIsThisPlayersTurnAsync(
        SettleForceRequest request,
        CancellationToken cancelToken)
    {
        ServiceResult<CurrentCampaignTurn> turnResult = await campaignTurnService.GetCurrentCampaignTurnAsync(request.GameId, cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            const string error = "No turn is in progress in this game, so nothing can be founded.";
            logger.LogWarning("No current campaign turn for Game Id {GameId}, so the settle order by Player Id {PlayerId} was refused. Errors: {Errors}",
                request.GameId, request.PlayerId, string.Join("; ", turnResult.Errors));

            return (0, 0, ServiceResult<SettleForceResult>.Fail(error));
        }

        CurrentCampaignTurn currentTurn = turnResult.SuccessValue;

        if (currentTurn.PlayerId != request.PlayerId)
        {
            string error = $"It is {currentTurn.FactionName}'s turn, so you cannot found a settlement yet.";
            logger.LogInformation("Player Id {PlayerId} tried to settle during Player Id {CurrentPlayerId}'s turn in Game Id {GameId}.",
                request.PlayerId, currentTurn.PlayerId, request.GameId);

            return (0, 0, ServiceResult<SettleForceResult>.Forbidden(error));
        }

        if (currentTurn.PlayerTurnId is not int playerTurnId)
        {
            const string error = "Your turn has not been opened properly, so the founding cannot be recorded.";
            logger.LogError("Game Id {GameId} has a current campaign turn for Player Id {PlayerId} but no open Player Turn to record a founding against.",
                request.GameId, request.PlayerId);

            return (0, 0, ServiceResult<SettleForceResult>.Fail(error));
        }

        return (playerTurnId, currentTurn.CurrentRoundNumber, null);
    }
}
