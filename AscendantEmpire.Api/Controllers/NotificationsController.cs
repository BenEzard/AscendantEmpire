using AscendantEmpire.Api.Utilities;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Notifications.Classes;
using AscendantEmpire.Application.Features.Notifications.Handlers;
using AscendantEmpire.BackendContracts.Notifications.GetPlayerNotifications;
using AscendantEmpire.FrontendContracts;
using AscendantEmpire.FrontendContracts.Notifications;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Api.Controllers;

[ApiController]
[Route("[controller]")]
[Authorize]
public class NotificationsController : ControllerBase
{
    /// <summary>
    /// Get the calling Player's notification digest: what changed for them in the Round that just closed.
    /// </summary>
    /// <remarks>
    /// Each line arrives composed, with its subjects' current display names already in it. A first contact is reported on the Player's next Turn instead, which may be in the same Round. Empty when there is nothing to report.
    /// </remarks>
    /// <response code="200">The Player's notifications, grouped type by type</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game or Player not found</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet]
    [ProducesResponseType(typeof(IPlayerNotificationFeed), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetPlayerNotificationsAsync(
        [FromServices] IMediator mediator,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<IReadOnlyCollection<PlayerNotificationItem>> response =
            await mediator.Send(new GetPlayerNotificationsRequest(gameId, playerId), cancelToken);

        return response.ToActionResult(contract => new DTPlayerNotificationFeed
        {
            Notifications = [.. contract ?? []]
        });
    }
}
