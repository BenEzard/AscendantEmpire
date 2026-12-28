using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to divide one unled Force into several smaller ones where it stands.
/// </summary>
/// <remarks>
/// <para>
/// The game and player come from the caller's game token, so a split order cannot be aimed at another player's Forces. The tile is never sent: the groups
/// stand where the Force already stood.
/// </para>
/// <para>
/// <c>GroupSizes</c> is the whole parameterisation of the split, in the order the player composed it. The <b>first</b> group is the one the original Force
/// keeps. Casualty counts are deliberately absent — see <see cref="UnledSplitRules.ApportionByLargestRemainder"/>.
/// </para>
/// </remarks>
public record SplitForceRequest(
    int GameId,
    int PlayerId,
    int UnitInstanceId,
    IReadOnlyCollection<int> GroupSizes
) : IRequest<ServiceResult<SplitForceResult>>;

internal class SplitForceRequestValidator : Validator<SplitForceRequest>
{
    public SplitForceRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.UnitInstanceId)
            .GreaterThan(0).WithMessage("Unit Instance Id is required.");

        // Only the shape of the list is judged here. Whether these sizes are a legal division of *this* Force needs the Force's strength and its tag's
        // quantum, which the handler loads — see UnledSplitRules.
        RuleFor(x => x.GroupSizes)
            .NotNull().WithMessage("The group sizes to split into are required.")
            .Must(groupSizes => groupSizes != null && groupSizes.Count > 0).WithMessage("The group sizes to split into are required.");

        RuleForEach(x => x.GroupSizes)
            .GreaterThan(0).WithMessage("Every group size must be greater than zero.");
    }
}

/// <summary>
/// Divides an unled Force into the groups the player composed, immediately and at the cost of its whole Turn.
/// </summary>
/// <remarks>
/// <para>
/// The original Force <b>survives</b>, holding the first group, rather than being destroyed and recreated. That keeps its identity, its history and its
/// standing orders intact — and the completed order row written below needs a surviving Force to hang off, since <c>ForceOrder.UnitInstanceId</c> is a real
/// foreign key.
/// </para>
/// <para>
/// A <c>ForceOrder</c> is written as a completed audit record, with the created Forces as <c>Result</c> participants, because that row is what the event log
/// reads — see <c>docs/plans/force-instances-roadmap.md</c>, Phase 3.
/// </para>
/// </remarks>
internal class SplitForceHandler(
    ILogger<SplitForceHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IOwnCampaignTurnService ownCampaignTurnService,
    IForceContextActionService contextActionService,
    IForceLifecycleWriter forceLifecycleWriter,
    ICargoDivisionService cargoDivisionService,
    ISpottingService spottingService
) : IRequestHandler<SplitForceRequest, ServiceResult<SplitForceResult>>
{
    public async Task<ServiceResult<SplitForceResult>> Handle(SplitForceRequest request, CancellationToken cancelToken)
    {
        var validator = new SplitForceRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(SplitForceRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<SplitForceResult>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Tracked: the original's counts are reduced through the change tracker, and the new Forces are added to this same context so one transaction covers
        // both. Its tile comes along for the coordinates on the response, and the compiled snapshot's organisation tag for the authored quantum the
        // requested sizes are judged against.
        UnitInstance? force = await context.UnitInstances
            .Include(f => f.CampaignMap)
            .Include(f => f.UnitTemplate)
                .ThenInclude(t => t.Compiled!)
                .ThenInclude(c => c.OrganisationTag)
            .FirstOrDefaultAsync(f => f.Id == request.UnitInstanceId && f.GameId == request.GameId, cancelToken);

        if (force is null)
        {
            string error = $"Unit Instance Id {request.UnitInstanceId} is not in this game.";
            logger.LogWarning("Unit Instance Id {UnitInstanceId} was not found in Game Id {GameId}.", request.UnitInstanceId, request.GameId);

            return ServiceResult<SplitForceResult>.NotFound(error);
        }

        if (force.PlayerId != request.PlayerId)
        {
            string error = $"Unit Instance Id {request.UnitInstanceId} does not belong to you.";
            logger.LogWarning("Player Id {PlayerId} tried to split Unit Instance Id {UnitInstanceId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, request.UnitInstanceId, force.PlayerId);

            return ServiceResult<SplitForceResult>.Forbidden(error);
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "split a force", cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return new ServiceResult<SplitForceResult> { StatusCode = turnResult.StatusCode, Errors = turnResult.Errors };
        }

        (int playerTurnId, int roundNumber) = turnResult.SuccessValue;

        // The rules themselves, re-run against freshly loaded state rather than trusting the toolbar that rendered the button.
        ServiceResult<ForceActionAvailability> availabilityResult = await contextActionService.EvaluateActionAsync(
            request.GameId,
            request.PlayerId,
            [request.UnitInstanceId],
            ForceActionType.SplitForce,
            cancelToken);

        if (availabilityResult.HasSucceeded == false || availabilityResult.SuccessValue is null)
        {
            const string error = "The split order could not be judged against the force's current situation.";
            logger.LogWarning("Could not evaluate {ActionType} for Unit Instance Id {UnitInstanceId}: {Errors}",
                ForceActionType.SplitForce, request.UnitInstanceId, string.Join("; ", availabilityResult.Errors));

            return ServiceResult<SplitForceResult>.Fail(availabilityResult.Errors.Prepend(error));
        }

        ForceActionAvailability availability = availabilityResult.SuccessValue;

        if (availability.IsEnabled == false)
        {
            // The strategy's own wording, which is already written to be shown to the player as it stands.
            logger.LogInformation("Refused {ActionType} for Unit Instance Id {UnitInstanceId}: {Reasons}",
                ForceActionType.SplitForce, request.UnitInstanceId, string.Join("; ", availability.DisabledReasons));

            return ServiceResult<SplitForceResult>.Fail(availability.DisabledReasons);
        }

        // The strategy also allows Forces that only the split-formations order can describe, so those are turned away here.
        string? wrongOrderError = await GetWrongOrderErrorAsync(context, force, cancelToken);

        if (wrongOrderError is not null)
        {
            logger.LogInformation("Refused {ActionType} for Unit Instance Id {UnitInstanceId}: {Reasons}", ForceActionType.SplitForce, force.Id, wrongOrderError);

            return ServiceResult<SplitForceResult>.Fail(wrongOrderError);
        }

        // The strategy says this Force *can* split; this says whether the sizes asked for are a division it is allowed to take.
        int totalStrength = force.HealthyCount + force.InjuredCount;
        List<int> groupSizes = [.. request.GroupSizes];

        List<string> sizeErrors = UnledSplitRules.ValidateGroupSizes(force.UnitTemplate.Compiled?.OrganisationTag, totalStrength, groupSizes);

        if (sizeErrors.Count > 0)
        {
            logger.LogInformation("Refused a split of Unit Instance Id {UnitInstanceId} into [{GroupSizes}]: {Reasons}",
                request.UnitInstanceId, string.Join(", ", groupSizes), string.Join("; ", sizeErrors));

            return ServiceResult<SplitForceResult>.Fail(sizeErrors);
        }

        List<PieceTroops> groupTroops = UnitDivisionRules.ShareTroops(groupSizes, force.HealthyCount, force.InjuredCount);

        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancelToken);

        if (await UnitDivision.TryClaimAsync(context, [force], cancelToken) == false)
        {
            await transaction.RollbackAsync(cancelToken);

            logger.LogInformation("Refused {ActionType} for Unit Instance Id {UnitInstanceId}: {Reasons}",
                ForceActionType.SplitForce, force.Id, UnitDivision.FORCE_CHANGED_ERROR);

            return ServiceResult<SplitForceResult>.Fail(UnitDivision.FORCE_CHANGED_ERROR);
        }

        // The new Forces are built first, while the original still holds the values they copy.
        List<UnitInstance> newForces = [.. groupSizes.Zip(groupTroops, (size, troops) => UnitDivision.CreatePiece(force, size, troops)).Skip(1)];

        UnitDivision.Reduce(force, groupSizes[0], groupTroops[0]);

        // Saves, and joins the transaction opened above, so the reduced original and the new Forces commit together with the rows that record them.
        ServiceResultBase recordResult = await forceLifecycleWriter.CreateAsync(context, newForces, playerTurnId, cancelToken);

        if (recordResult.HasSucceeded)
        {
            recordResult = await cargoDivisionService.DivideAsync(context, force, newForces, cancelToken);
        }

        if (recordResult.HasSucceeded == false)
        {
            await transaction.RollbackAsync(cancelToken);

            const string error = "The split could not be recorded, so the force has been left as it was.";
            logger.LogError("Recording the {NewForceCount} new forces for a split of Unit Instance Id {UnitInstanceId} failed: {Errors}",
                newForces.Count, request.UnitInstanceId, string.Join("; ", recordResult.Errors));

            return ServiceResult<SplitForceResult>.Fail(recordResult.Errors.Prepend(error));
        }

        await spottingService.CopySpottingAsync(
            context,
            force.GameId,
            ForceKey.Of(force.Id, force.CommandId),
            [.. newForces.Select(created => ForceKey.Of(created.Id, created.CommandId))],
            cancelToken);

        // Written after the creation, because the Result participants need the new Forces' ids.
        context.ForceOrders.Add(new ForceOrder
        {
            GameId = force.GameId,
            UnitInstanceId = force.Id,
            CommandId = null,
            OrderType = ForceOrderType.SplitForce,
            // A split resolves at once rather than becoming a standing order, so the row is an audit record of something finished.
            OrderStatus = ForceOrderStatus.Completed,
            TargetCampaignMapTileId = force.CampaignMapTileId,
            CreatedTurnNumber = roundNumber,
            CompletedTurnNumber = roundNumber,
            Participants =
            [
                new ForceOrderParticipant { UnitInstanceId = force.Id, Role = ForceOrderParticipantRole.Primary },
                .. newForces.Select(created => new ForceOrderParticipant
                {
                    UnitInstanceId = created.Id,
                    Role = ForceOrderParticipantRole.Result
                })
            ]
        });

        await context.SaveChangesAsync(cancelToken);
        await transaction.CommitAsync(cancelToken);

        logger.LogInformation("Player Id {PlayerId} split Unit Instance Id {UnitInstanceId} into [{GroupSizes}].",
            request.PlayerId, force.Id, string.Join(", ", groupSizes));

        return ServiceResult<SplitForceResult>.Succeed(new SplitForceResult
        {
            XCoord = force.CampaignMap.XCoord,
            YCoord = force.CampaignMap.YCoord,
            Groups = BuildGroups(force, newForces)
        });
    }

    /// <summary>
    /// Why group sizes alone cannot describe a split of this Unit, or null when it is unled and stands alone.
    /// </summary>
    private static async Task<string?> GetWrongOrderErrorAsync(AscendantEmpireContext context, UnitInstance force, CancellationToken cancelToken)
    {
        string name = force.Name ?? force.UnitTemplate.Compiled?.DisplayName ?? force.UnitTemplate.DisplayName;

        if (force.UnitTemplate.Compiled?.OrganisationTag is not { LeadershipModel: LeadershipModel.Unled })
        {
            return $"{name} is not an unled force, so it cannot be split into groups this way.";
        }

        bool servesBesideOthers = force.CommandId is int commandId
            && await context.UnitInstances.AnyAsync(unit => unit.CommandId == commandId && unit.Id != force.Id && unit.HealthyCount + unit.InjuredCount > 0, cancelToken);

        return servesBesideOthers ? $"{name} is part of a command, so the whole command has to be split." : null;
    }

    /// <summary>
    /// Describes the Forces the split produced, in the order the sizes were asked for, with the original first.
    /// </summary>
    private static List<SplitForceGroup> BuildGroups(UnitInstance force, IReadOnlyCollection<UnitInstance> newForces)
    {
        return
        [
            .. newForces.Prepend(force).Select(group => new SplitForceGroup
            {
                UnitInstanceId = group.Id,
                Size = group.InitialStrength,
                HealthyCount = group.HealthyCount,
                InjuredCount = group.InjuredCount,
                IsOriginalForce = group == force
            })
        ];
    }
}
