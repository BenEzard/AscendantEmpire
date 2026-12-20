using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Turns.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Diplomacy.Handlers;

/// <summary>
/// A request to stay put beside the enemies on a tile, whether unseen or not.
/// </summary>
public record AnswerEncounterRequest(int GameId, int PlayerId, int CampaignMapTileId) : IRequest<ServiceResultBase>;

internal class AnswerEncounterRequestValidator : Validator<AnswerEncounterRequest>
{
    public AnswerEncounterRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.CampaignMapTileId)
            .GreaterThan(0).WithMessage("Campaign Map Tile Id is required.");
    }
}

/// <summary>
/// Records the Player's answer for every enemy they have spotted on the tile, so they are not asked about those Forces again while they stay in Sight.
/// </summary>
/// <remarks>
/// Making contact and attacking have orders of their own. A tile holding only hidden enemies is refused in the same words as an empty one.
/// </remarks>
internal class AnswerEncounterHandler(
    ILogger<AnswerEncounterHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IOwnCampaignTurnService ownCampaignTurnService,
    IEncounterAnswerWriter encounterAnswerWriter
) : IRequestHandler<AnswerEncounterRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(AnswerEncounterRequest request, CancellationToken cancelToken)
    {
        var validator = new AnswerEncounterRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            logger.LogWarning("Validation failed for {Request}. Errors: {Errors}", nameof(AnswerEncounterRequest), string.Join("; ", errors));

            return Fail(errors.Prepend($"Validation failed for {nameof(AnswerEncounterRequest)}."));
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "decide what to do about them", cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return turnResult;
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        int answeredCount = await encounterAnswerWriter.AnswerAsync(context, request.GameId, request.PlayerId, request.CampaignMapTileId, turnResult.SuccessValue.RoundNumber, cancelToken);

        if (answeredCount == 0)
        {
            return Fail("They are no longer here.");
        }

        await context.SaveChangesAsync(cancelToken);

        logger.LogInformation("Player Id {PlayerId} answered for {AnsweredCount} enemy Force(s) on Campaign Map Tile Id {CampaignMapTileId} in Round {RoundNumber}.",
            request.PlayerId, answeredCount, request.CampaignMapTileId, turnResult.SuccessValue.RoundNumber);

        return SuccessNoContent();
    }
}
