using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.FrontendContracts.Turns.EndCampaignTurnOrder;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Handlers;

public record EndCampaignTurnRequest(
    int GameId,
    int PlayerId,
    EndTurnMode EndTurnMode
) : IRequest<ServiceResult<EndCampaignTurnOutcome>>;

public record EndCampaignTurnOutcome : IEndCampaignTurnOutcome
{
    public bool TurnEnded { get; set; }
    public bool RoundEnded { get; set; }
    public int? VictoryAchievedByPlayerId { get; set; }

    /// <summary>
    /// List of Pending Actions which the Player might want to do before the end of turn. e.g. Move units, select research.
    /// </summary>
    public List<PossibleAction> PossibleActions { get; set; } = [];

    /// <summary>
    /// The contract's view of <see cref="PossibleActions"/>.
    /// </summary>
    /// <remarks>
    /// Implemented explicitly so the serialized payload keeps the concrete list above. The interface is here to describe the wire shape to callers,
    /// not to reshape what goes over it.
    /// </remarks>
    IReadOnlyCollection<IPossibleAction> IEndCampaignTurnOutcome.PossibleActions => PossibleActions;
}

internal class EndCampaignTurnRequestValidator : Validator<EndCampaignTurnRequest>
{
    public EndCampaignTurnRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.EndTurnMode)
            .IsInEnum().WithMessage("End Turn Mode is not valid.");
    }
}

internal class EndCampaignTurnHandler(
    ILogger<EndCampaignTurnHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IEndCampaignTurnPossibleActionService possibleActionService,
    ICampaignRoundService campaignRoundService,
    ICampaignTurnAccessService campaignTurnAccessService) : IRequestHandler<EndCampaignTurnRequest, ServiceResult<EndCampaignTurnOutcome>>
{

    public async Task<ServiceResult<EndCampaignTurnOutcome>> Handle(EndCampaignTurnRequest request, CancellationToken cancelToken)
    {
        // Validate the request object
        var validateRequest = new EndCampaignTurnRequestValidator();
        ValidationResult validationResult = validateRequest.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(EndCampaignTurnRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<EndCampaignTurnOutcome>.Fail(errors.Prepend(error));
        }

        // Validate
        //      the Game is active,
        //      the Player is a part of it,
        //      it's the Player's turn.
        ServiceResult<CurrentCampaignTurn> currentTurnResult = await ValidateGameAndPlayerAsync(request.GameId, request.PlayerId, cancelToken);
        if (currentTurnResult.HasSucceeded == false || currentTurnResult.SuccessValue is null)
        {
            return ServiceResult<EndCampaignTurnOutcome>.Fail(currentTurnResult.Errors);
        }

        CurrentCampaignTurn currentTurn = currentTurnResult.SuccessValue;

        // Developer_AllAboutMe is meant to skip every other Player's Turn and come straight back round to this one. Nothing implements that yet, so
        // say so plainly rather than quietly ending a single Turn, which is not what the caller asked for.
        if (request.EndTurnMode == EndTurnMode.Developer_AllAboutMe)
        {
            const string error = "The developer end turn mode is not implemented.";
            logger.LogWarning("{Error} Game Id {GameId}, Player Id {PlayerId}.", error, request.GameId, request.PlayerId);

            return ServiceResult<EndCampaignTurnOutcome>.Fail(error);
        }

        // At this point the Turn can technically be ended, but if this is the first request to end it we check whether there is anything outstanding
        // the Player *could* still do. Finding something is not a refusal: it comes back so the client can offer the Player the chance to deal with
        // it, and the Player ends the Turn for real by asking again with EndTurnMode.ForceEnd.
        if (request.EndTurnMode == EndTurnMode.CheckForActions)
        {
            var possibleActionContext = new PossibleActionContext(request.GameId, request.PlayerId, currentTurn.CurrentRoundNumber);
            IReadOnlyList<PossibleAction> possibleActions = await possibleActionService.GetPossibleActionsAsync(possibleActionContext, cancelToken);

            if (possibleActions.Count > 0)
            {
                // Inform the player of outstanding actions without ending the turn.
                return ServiceResult<EndCampaignTurnOutcome>.Succeed(new EndCampaignTurnOutcome
                {
                    TurnEnded = false,
                    RoundEnded = false,
                    PossibleActions = [.. possibleActions]
                });
            }

            // Nothing outstanding, so there is nothing to prompt about and the check becomes the end of the Turn, which is exactly what
            // EndTurnMode.CheckForActions promises. Fall through and end it.
        }

        // TODO: This needs a bit of a change. You might move some units,
        //      then hit 'end turn' which triggers your units with pre-arranged orders to move/do actions.
        //      then some of those units may have remaining movement points, so you have to let the user move them as well.
        //
        //      At the start of the turn you have a list of units to move. Then after the auto-actions, you might have more to move.
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Not cancellable: a Player who ends their Turn and closes the page has still ended it.
        ServiceResult<EndedTurn> endTurnResult = await campaignRoundService.EndTurnAsync(context, currentTurn.TurnQueueId, request.PlayerId, CancellationToken.None);

        if (endTurnResult.HasSucceeded == false || endTurnResult.SuccessValue is null)
        {
            logger.LogWarning("The Campaign Turn of Player Id {PlayerId} in Game Id {GameId} was not ended. Errors: {Errors}", request.PlayerId, request.GameId, string.Join("; ", endTurnResult.Errors));

            return ServiceResult<EndCampaignTurnOutcome>.Fail(endTurnResult.Errors);
        }

        // No possible actions, because it is now somebody else's Turn.
        return ServiceResult<EndCampaignTurnOutcome>.Succeed(new EndCampaignTurnOutcome
        {
            TurnEnded = true,
            RoundEnded = endTurnResult.SuccessValue.RoundEnded,
            PossibleActions = []
        });
    }

    /// <summary>
    /// Validate the Game is active, the Player is a part of it, and that it is currently the Player's turn.
    /// </summary>
    /// <returns>Returns the current turn information if all validations pass.</returns>
    private async Task<ServiceResult<CurrentCampaignTurn>> ValidateGameAndPlayerAsync(int gameId, int playerId, CancellationToken cancelToken)
    {
        // The Game being active with this Player in it, and a Turn being open at all, are the same two checks the read-only possible-actions request
        // makes, so they are shared. Only what follows — the Turn having to be *this* Player's — is particular to ending one.
        CampaignTurnAccess access = await campaignTurnAccessService.GetCampaignTurnAccessAsync(gameId, playerId, cancelToken);

        switch (access.Status)
        {
            case CampaignTurnAccessStatus.PlayerNotInGame:
            case CampaignTurnAccessStatus.NoTurnInProgress:
                return ServiceResult<CurrentCampaignTurn>.NotFound(access.Errors);

            case CampaignTurnAccessStatus.Failed:
                return ServiceResult<CurrentCampaignTurn>.Fail(access.Errors);
        }

        CurrentCampaignTurn currentTurn = access.CurrentTurn!;

        // Confirm it is the Player's turn. A refusal here, unlike on the read-only route: a Player asking to end a Turn that is not theirs is asking for
        // something the game will not do, not merely asking a question with a dull answer.
        if (currentTurn.PlayerId != playerId)
        {
            string error = $"It is not Player Id {playerId}'s turn.";
            logger.LogWarning("{Error}", error);
            return ServiceResult<CurrentCampaignTurn>.Fail(error);
        }

        return ServiceResult<CurrentCampaignTurn>.Succeed(currentTurn);
    }
}
