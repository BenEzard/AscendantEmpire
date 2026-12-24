using AscendantEmpire.Api.Utilities;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Turns.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.Turns.GetCurrentBattleTurn;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.FrontendContracts;
using AscendantEmpire.FrontendContracts.Turns.EndBattleTurn;
using AscendantEmpire.FrontendContracts.Turns.EndCampaignTurnOrder;
using AscendantEmpire.FrontendContracts.Turns.GetCampaignPossibleActions;
using AscendantEmpire.FrontendContracts.Turns.GetCurrentBattleTurn;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Api.Controllers;

[ApiController]
[Route("[controller]")]
// Every action here needs a game token: the game and player are read from the token's claims,
// not from the request. A user token (no game entered yet) is rejected by TryGetGameContext.
[Authorize]
public class TurnController : ControllerBase
{
    /// <summary>
    /// Get a Player's position in the Turn Roster for the current Game
    /// </summary>
    /// <response code="200">Turn information for Campaign and Battle Maps</response>
    /// <response code="400">Returns an error response with an array of errors in the event of a failed request due to client error, such as invalid input</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Returns an error response when a Game, Player or TurnQueue not found</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("campaign")]
    [ProducesResponseType(typeof(CurrentCampaignTurn), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetPlayerTurnAsync(
        [FromServices] ICampaignTurnService campaignTurnService,
        CancellationToken cancelToken)
    {
        // Game and player come from the token, so the caller can't read another game's turn state or learn the name of somebody they have not met.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<CurrentCampaignTurn> response = await campaignTurnService.GetCurrentCampaignTurnForViewerAsync(gameId, playerId, cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Get the actions a Player still has outstanding on the open Campaign Turn
    /// </summary>
    /// <remarks>
    /// <para>The same list an end-turn check reports, read without touching the Turn. It exists because the end-turn route cannot be used to ask the
    /// question: in <see cref="EndTurnMode.CheckForActions"/> mode it <i>ends</i> the Turn when it finds nothing outstanding, so a client populating a
    /// notifications panel as the Player opens their Game would end their Turn for them.</para>
    /// <para>Another Player's Turn, and a Game with no Turn open, both answer an empty list with
    /// <see cref="ICampaignPossibleActions.IsYourTurn"/> false rather than failing — a Player may open their Game at any point in the Round.</para>
    /// </remarks>
    /// <param name="mediator">Mediator used to dispatch the request.</param>
    /// <param name="cancelToken">Cancellation token.</param>
    /// <response code="200">Whether it is the caller's Turn, and what they have outstanding on it</response>
    /// <response code="400">Returns an error response with an array of errors in the event of a failed request due to client error, such as invalid input</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Returns an error response when the Game was not found, or the Player is not part of it</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("possible-actions")]
    [ProducesResponseType(typeof(ICampaignPossibleActions), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetPossibleActionsAsync(
        [FromServices] IMediator mediator,
        CancellationToken cancelToken)
    {
        // Game and player come from the token, so a caller cannot read what another Player has outstanding.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<CampaignPossibleActions> response = await mediator.Send(new GetCampaignPossibleActionsRequest(gameId, playerId), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// End a Player's Campaign Turn
    /// </summary>
    /// <remarks>
    /// <para>Sent twice in the ordinary case. The first call asks in <see cref="EndTurnMode.CheckForActions"/> mode: anything the Player might still
    /// want to do comes back in <see cref="IEndCampaignTurnOutcome.PossibleActions"/> with <c>TurnEnded</c> false, and the Turn keeps running. The
    /// Player either deals with those or accepts them, and the client asks again with <paramref name="force"/> set to end the Turn regardless.</para>
    /// <para>When the first call finds nothing outstanding it ends the Turn there and then, so a Player with nothing left to do is not asked to
    /// confirm something the game already knows is finished.</para>
    /// </remarks>
    /// <param name="mediator">Mediator used to dispatch the end-turn request.</param>
    /// <param name="cancelToken">Cancellation token.</param>
    /// <param name="force">End the Turn regardless of anything the Player has left outstanding. Defaults to false, which checks first.</param>
    /// <response code="200">The outcome of the request: either the Turn ended, or the actions that are still outstanding</response>
    /// <response code="400">Returns an error response with an array of errors in the event of a failed request due to client error, such as invalid input</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Returns an error response when a Game, Player or TurnQueue not found</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("end-campaign")]
    [ProducesResponseType(typeof(IEndCampaignTurnOutcome), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> EndPlayerTurnAsync(
        [FromServices] IMediator mediator,
        CancellationToken cancelToken,
        [FromQuery] bool force = false)
    {
        // Game and player come from the token, so the caller can't end someone else's turn. All the request carries is whether the Player has already
        // been shown what they have outstanding and chosen to end anyway — the identity is not theirs to choose.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        EndTurnMode endTurnMode = force ? EndTurnMode.ForceEnd : EndTurnMode.CheckForActions;

        ServiceResult<EndCampaignTurnOutcome> response = await mediator.Send(new EndCampaignTurnRequest(gameId, playerId, endTurnMode), cancelToken);

        // The generic overload, so the outcome travels in the body — the non-generic one answers with a bare status code and the Player would never
        // see what they had outstanding.
        return response.ToActionResult();
    }

    /// <summary>
    /// Get whose Turn it is on a Battle the caller is fighting
    /// </summary>
    /// <response code="200">The battle Turn in progress</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">The Battle does not exist, is over, or is not one the caller is fighting</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("battles/{battleId:int}")]
    [ProducesResponseType(typeof(ICurrentBattleTurn), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetCurrentBattleTurnAsync(
        [FromServices] IMediator mediator,
        int battleId,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<CurrentBattleTurn> response = await mediator.Send(new GetCurrentBattleTurnRequest(gameId, playerId, battleId), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// End the caller's Turn on a Battle
    /// </summary>
    /// <remarks>
    /// Works as ending a Campaign Turn does: without <paramref name="force"/>, any of the caller's Forces on this Battle that can still move are reported back and the
    /// Turn keeps running. With none left to move, the Turn ends there and then.
    /// </remarks>
    /// <param name="mediator">Mediator used to dispatch the request.</param>
    /// <param name="battleId">The Battle whose Turn is ending.</param>
    /// <param name="cancelToken">Cancellation token.</param>
    /// <param name="force">End the Turn even if Forces can still move. Defaults to false, which checks first.</param>
    /// <response code="200">Either the Turn ended, or the Forces that can still move</response>
    /// <response code="400">It is not the caller's battle Turn, or it has already ended</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">The Battle does not exist, is over, or is not one the caller is fighting</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("battles/{battleId:int}/end-turn")]
    [ProducesResponseType(typeof(IEndBattleTurnOutcome), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> EndBattleTurnAsync(
        [FromServices] IMediator mediator,
        int battleId,
        CancellationToken cancelToken,
        [FromQuery] bool force = false)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<EndBattleTurnOutcome> response = await mediator.Send(new EndBattleTurnRequest(gameId, playerId, battleId, force), cancelToken);

        return response.ToActionResult();
    }
}
