using AscendantEmpire.Api.Utilities;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementTerritory;
using AscendantEmpire.FrontendContracts;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Api.Controllers;

[ApiController]
[Route("[controller]")]
// Every action here needs a game token: the game and player are read from the token's claims, so a caller can only ever read a Settlement they hold. A user token
// (no game entered yet) is rejected by TryGetGameContext.
[Authorize]
public class SettlementsController : ControllerBase
{
    /// <summary>
    /// Get the tiles one of the calling Player's Settlements owns, and the ring of tiles around them, for the Settlement Manager's Territory page.
    /// </summary>
    /// <remarks>
    /// Territory tiles are reported in full. Ring tiles follow the campaign map's fog: nothing where never explored, remembered terrain and undepleted yields where
    /// out of sight, and the full picture where in sight. Each tile carries its world coordinate and its offset from the Settlement's own tile.
    /// </remarks>
    /// <response code="200">The Settlement's territory and the ring around it</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game not found, or no Settlement with this id that the Player holds</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("{settlementId:int}/territory")]
    [ProducesResponseType(typeof(ISettlementTerritory), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetSettlementTerritoryAsync(
        [FromServices] IMediator mediator,
        int settlementId,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<SettlementTerritory> response = await mediator.Send(new GetSettlementTerritoryRequest(gameId, playerId, settlementId), cancelToken);

        return response.ToActionResult();
    }
}
