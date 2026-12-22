using AscendantEmpire.Api.Utilities;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Domestic.Handlers;
using AscendantEmpire.BackendContracts.Domestic.GetEdicts;
using AscendantEmpire.BackendContracts.Domestic.SaveEdicts;
using AscendantEmpire.FrontendContracts;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Api.Controllers;

/// <summary>
/// The Domestic Advisor's per-player orders: the edicts, rations among them. All endpoints are game-scoped — the game and player are read from the caller's game
/// token, never from the request.
/// </summary>
[ApiController]
[Route("[controller]")]
public class DomesticController : ControllerBase
{
    /// <summary>
    /// Get the calling player's edicts: their Forces' ration, and the ration of Civilians and of each subjugated status and nationality they hold.
    /// </summary>
    /// <response code="200">The player's edicts</response>
    /// <response code="403">No game entered (the token has no game context)</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [Authorize]
    [HttpGet("edicts")]
    [ProducesResponseType(typeof(GetEdictsResult), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetEdictsAsync(
        [FromServices] IMediator mediator,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int _, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<GetEdictsResult> response = await mediator.Send(new GetEdictsRequest(playerId), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Save the calling player's edicts. Every ration named is written; a group left out keeps what it had. Refused whole if any ration or group is invalid.
    /// </summary>
    /// <response code="204">The edicts were saved</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">No game entered (the token has no game context)</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [Authorize]
    [HttpPut("edicts")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> SaveEdictsAsync(
        [FromServices] IMediator mediator,
        [FromBody] SaveEdictsDto request,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int _, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new SaveEdictsRequest(playerId, request), cancelToken);

        return response.ToActionResult();
    }
}
