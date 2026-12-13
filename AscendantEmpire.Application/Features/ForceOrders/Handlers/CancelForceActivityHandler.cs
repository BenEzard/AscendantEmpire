using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Activities;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.ForceOrders.CancelForceActivity;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to cancel whatever a Force is engaged in.
/// </summary>
public record CancelForceActivityRequest(
    int GameId,
    int PlayerId,
    int UnitInstanceId
) : IRequest<ServiceResult<CancelForceActivityResult>>;

internal class CancelForceActivityRequestValidator : Validator<CancelForceActivityRequest>
{
    public CancelForceActivityRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.UnitInstanceId)
            .GreaterThan(0).WithMessage("Unit Instance Id is required.");
    }
}

/// <summary>
/// Finds the activity a Force is engaged in and has it cancel itself, in one transaction.
/// </summary>
/// <remarks>
/// Knows nothing of any particular activity: the consequences are the <see cref="IForceActivity"/>'s own.
/// </remarks>
internal class CancelForceActivityHandler(
    ILogger<CancelForceActivityHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IOwnCampaignTurnService ownCampaignTurnService,
    IForceActionContextBuilder contextBuilder,
    IEnumerable<IForceActivity> activities
) : IRequestHandler<CancelForceActivityRequest, ServiceResult<CancelForceActivityResult>>
{
    public async Task<ServiceResult<CancelForceActivityResult>> Handle(CancelForceActivityRequest request, CancellationToken cancelToken)
    {
        var validator = new CancelForceActivityRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            logger.LogWarning("Validation failed for {Request}. Errors: {Errors}", nameof(CancelForceActivityRequest), string.Join("; ", errors));

            return ServiceResult<CancelForceActivityResult>.Fail(errors.Prepend($"Validation failed for {nameof(CancelForceActivityRequest)}."));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        UnitInstance? force = await context.UnitInstances
            .FirstOrDefaultAsync(f => f.Id == request.UnitInstanceId && f.GameId == request.GameId, cancelToken);

        if (force is null)
        {
            logger.LogWarning("Unit Instance Id {UnitInstanceId} was not found in Game Id {GameId}.", request.UnitInstanceId, request.GameId);

            return ServiceResult<CancelForceActivityResult>.NotFound($"Unit Instance Id {request.UnitInstanceId} is not in this game.");
        }

        if (force.PlayerId != request.PlayerId)
        {
            logger.LogWarning("Player Id {PlayerId} tried to cancel the activity of Unit Instance Id {UnitInstanceId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, request.UnitInstanceId, force.PlayerId);

            return ServiceResult<CancelForceActivityResult>.Forbidden($"Unit Instance Id {request.UnitInstanceId} does not belong to you.");
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "cancel this", cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return new ServiceResult<CancelForceActivityResult> { StatusCode = turnResult.StatusCode, Errors = turnResult.Errors };
        }

        ForceActionForce? selectedForce = (await contextBuilder.BuildAsync(request.GameId, request.PlayerId, [request.UnitInstanceId], cancelToken))?.Single().SelectedForce;
        IForceActivity? activity = selectedForce is null ? null : activities.FirstOrDefault(candidate => candidate.IsUnderway(selectedForce));

        if (selectedForce is null || activity is null)
        {
            logger.LogInformation("Unit Instance Id {UnitInstanceId} has no activity to cancel.", request.UnitInstanceId);

            return ServiceResult<CancelForceActivityResult>.Fail("This force is not doing anything that can be cancelled.");
        }

        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancelToken);

        ServiceResultBase cancelResult = await activity.CancelAsync(context, force, turnResult.SuccessValue.PlayerTurnId, cancelToken);

        if (cancelResult.HasSucceeded == false)
        {
            logger.LogWarning("Could not cancel the activity of Unit Instance Id {UnitInstanceId}: {Errors}", request.UnitInstanceId, string.Join("; ", cancelResult.Errors));

            return ServiceResult<CancelForceActivityResult>.Fail(cancelResult.Errors.Prepend("The activity could not be cancelled."));
        }

        await context.SaveChangesAsync(cancelToken);
        await transaction.CommitAsync(cancelToken);

        logger.LogInformation("Player Id {PlayerId} cancelled the activity of Unit Instance Id {UnitInstanceId} in Game Id {GameId} with '{CancelLabel}'.",
            request.PlayerId, request.UnitInstanceId, request.GameId, activity.CancelLabel);

        return ServiceResult<CancelForceActivityResult>.Succeed(new CancelForceActivityResult
        {
            UnitInstanceId = force.Id,
            CampaignMovementRemaining = ScaledAmount.FromRaw(force.CampaignMovementRemaining).ToDecimal(),
            Message = activity.DescribeCancelled(selectedForce)
        });
    }
}
