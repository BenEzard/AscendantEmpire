using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Notifications.Classes;
using AscendantEmpire.Application.Features.Notifications.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.Notifications.GetPlayerNotifications;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Notifications.Handlers;

public record GetPlayerNotificationsRequest(
    int GameId,
    int PlayerId
) : IRequest<ServiceResult<IReadOnlyCollection<PlayerNotificationItem>>>;

internal class GetPlayerNotificationsRequestValidator : Validator<GetPlayerNotificationsRequest>
{
    public GetPlayerNotificationsRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");
    }
}

/// <summary>
/// A Player's notification digest: what changed for them in the Round that just closed, composed into the lines they read.
/// </summary>
/// <remarks>
/// <para>
/// The window is the Round before the current one, so a Game's first Round answers with nothing. That is deliberately not the sightings feed's "since my last
/// Turn ended": a Player's own research is applied at the end of their own Turn, and a window anchored on their last ended Turn would surface the news the
/// instant they pressed End Turn. One Player a Round sees it then anyway — whoever ends the last Turn advances the Round inside their own request — and that is
/// accepted, since it is also the moment they would most want to be told.
/// </para>
/// <para>
/// Names are resolved here rather than stored, so a line shows what a subject is currently called. No consistency is claimed about a catalogue edited mid-Game;
/// the point is that one place knows how to look a name up, instead of every process that raises a notification.
/// </para>
/// </remarks>
internal class GetPlayerNotificationsHandler(
    ILogger<GetPlayerNotificationsHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ICampaignTurnService campaignTurnService
) : IRequestHandler<GetPlayerNotificationsRequest, ServiceResult<IReadOnlyCollection<PlayerNotificationItem>>>
{
    public async Task<ServiceResult<IReadOnlyCollection<PlayerNotificationItem>>> Handle(
        GetPlayerNotificationsRequest request,
        CancellationToken cancelToken)
    {
        var validator = new GetPlayerNotificationsRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(GetPlayerNotificationsRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<IReadOnlyCollection<PlayerNotificationItem>>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // The token already ties the caller to this Player, but a Player who is not in the Game is a request for nothing, and says so rather than answering with
        // an empty digest - which would read as a quiet Round.
        bool isPlayerInGame = await context.Players.AnyAsync(player => player.Id == request.PlayerId && player.GameId == request.GameId, cancelToken);

        if (isPlayerInGame == false)
        {
            string error = $"Player Id {request.PlayerId} was not found in Game Id {request.GameId}.";
            logger.LogWarning("{Error}", error);

            return ServiceResult<IReadOnlyCollection<PlayerNotificationItem>>.NotFound(error);
        }

        ServiceResult<int> currentRound = await campaignTurnService.GetCurrentRoundNumberAsync(context, request.GameId, cancelToken);

        if (currentRound.HasSucceeded == false)
        {
            // Passed on with its own status: no live lane is a NotFound, two of them a plain failure, and flattening them would hide the second.
            return new ServiceResult<IReadOnlyCollection<PlayerNotificationItem>>
            {
                StatusCode = currentRound.StatusCode,
                Errors = currentRound.Errors
            };
        }

        int reportedRoundNumber = currentRound.SuccessValue - 1;

        if (reportedRoundNumber < 1)
        {
            // A Game's first Round has no Round behind it, so there is nothing that can have changed yet.
            return ServiceResult<IReadOnlyCollection<PlayerNotificationItem>>.Succeed([]);
        }

        List<PlayerNotification> rows = await context.PlayerNotifications
            .AsNoTracking()
            .Where(row => row.GameId == request.GameId && row.PlayerId == request.PlayerId && row.RoundNumber == reportedRoundNumber)
            .ToListAsync(cancelToken);

        if (rows.Count == 0)
        {
            return ServiceResult<IReadOnlyCollection<PlayerNotificationItem>>.Succeed([]);
        }

        (PlayerNotificationSubjectType SubjectType, int SubjectId)[] subjects = [.. rows
            .Where(row => row.SubjectType is not null && row.SubjectId is not null)
            .Select(row => (row.SubjectType!.Value, row.SubjectId!.Value))
            .Distinct()];

        IReadOnlyDictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string> namesBySubject =
            await PlayerNotificationSubjectResolver.LoadAsync(context, subjects, cancelToken);

        PlayerNotificationItem[] notifications = [.. PlayerNotificationComposer
            .Compose(rows, namesBySubject)
            .Select(composed => new PlayerNotificationItem
            {
                NotificationType = composed.NotificationType,
                Category = composed.Category,
                Message = composed.Message,

                // Nothing writes a tile yet, so no line has anywhere to take the Player. The columns exist for the kinds that will.
                XCoord = null,
                YCoord = null
            })];

        logger.LogInformation(
            "Read {NotificationCount} notification(s) for Player Id {PlayerId} in Game Id {GameId} from Round {RoundNumber}, composed from {RowCount} row(s).",
            notifications.Length,
            request.PlayerId,
            request.GameId,
            reportedRoundNumber,
            rows.Count);

        return ServiceResult<IReadOnlyCollection<PlayerNotificationItem>>.Succeed(notifications);
    }
}
