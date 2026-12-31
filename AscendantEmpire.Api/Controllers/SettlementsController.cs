using AscendantEmpire.Api.Utilities;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.BackendContracts.Settlements.CreateCommand;
using AscendantEmpire.BackendContracts.Settlements.CreateUnit;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementAssetInputs;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementBuildings;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementExpansionOrder;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementPopulation;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementTerritory;
using AscendantEmpire.BackendContracts.Settlements.UpdateSettlementExpansionOrder;
using AscendantEmpire.FrontendContracts;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementAssetInputs;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementBuildings;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementExpansionOrder;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementPopulation;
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

    /// <summary>
    /// Get the buildings standing in one of the calling Player's Settlements, grouped by type, for the Settlement Manager's Buildings page.
    /// </summary>
    /// <remarks>
    /// Only types with a building in the Settlement are listed, and each upgrade step is its own type. Build points and hit points are on the display scale.
    /// </remarks>
    /// <response code="200">The Settlement's footprint and its buildings</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">No Settlement with this id that the Player holds</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("{settlementId:int}/buildings")]
    [ProducesResponseType(typeof(ISettlementBuildings), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetSettlementBuildingsAsync(
        [FromServices] IMediator mediator,
        int settlementId,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<SettlementBuildings> response = await mediator.Send(new GetSettlementBuildingsRequest(gameId, playerId, settlementId), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Get the births and arrivals of one of the calling Player's Settlements over its latest Rounds, for the Settlement Manager's Population page.
    /// </summary>
    /// <remarks>
    /// Newest Round first. A Round the Settlement had no meal in, such as the one it was completed in, is not listed.
    /// </remarks>
    /// <response code="200">The Settlement's latest Rounds</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">No Settlement with this id that the Player holds</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("{settlementId:int}/population")]
    [ProducesResponseType(typeof(ISettlementPopulation), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetSettlementPopulationAsync(
        [FromServices] IMediator mediator,
        int settlementId,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<SettlementPopulation> response = await mediator.Send(new GetSettlementPopulationRequest(gameId, playerId, settlementId), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Get what one of the calling Player's Settlements has harvested into store over its latest Rounds, by Asset, for the Settlement Manager's Stockpile page.
    /// </summary>
    /// <remarks>
    /// Oldest Round first, ending with the current one, with zero where nothing was stored. What was lost for want of storage is left out, and stock that only moved
    /// here, such as a camp delivery, is not counted.
    /// </remarks>
    /// <response code="200">The Rounds covered, and each Asset's figure for every one of them</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">No Settlement with this id that the Player holds, or the Game has no campaign turn queue</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("{settlementId:int}/asset-inputs")]
    [ProducesResponseType(typeof(ISettlementAssetInputs), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetSettlementAssetInputsAsync(
        [FromServices] IMediator mediator,
        int settlementId,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<SettlementAssetInputs> response = await mediator.Send(new GetSettlementAssetInputsRequest(gameId, playerId, settlementId), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Get the order one of the calling Player's finished Settlements expands into its territory, for the Territory page's Expansion Plans.
    /// </summary>
    /// <remarks>
    /// The Settlement's own tile is always first. The player's tiles come next, then the game's, then the Excluded tiles, which have no number. A tile the Settlement no
    /// longer owns is left out and the numbers closed up.
    /// </remarks>
    /// <response code="200">The numbered tiles in order, then the Excluded tiles</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game not found, or no finished Settlement with this id that the Player holds</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("{settlementId:int}/expansion-order")]
    [ProducesResponseType(typeof(ISettlementExpansionOrder), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetSettlementExpansionOrderAsync(
        [FromServices] IMediator mediator,
        int settlementId,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<SettlementExpansionOrder> response = await mediator.Send(new GetSettlementExpansionOrderRequest(gameId, playerId, settlementId), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Replace the order one of the calling Player's finished Settlements expands into its territory, and return it as the read would.
    /// </summary>
    /// <remarks>
    /// The body lists the player's tiles after the Settlement's own tile, and the tiles never to be worked, by world coordinate. A tile already in the order keeps its status
    /// wherever it moves, and a new one is Planned. A numbered tile in neither list becomes the game's, after the player's, and an Excluded one is cleared. A save naming
    /// the own tile, a tile outside the territory, a tile off the map, a tile twice or a tile in both lists is refused whole.
    /// </remarks>
    /// <response code="200">The saved order</response>
    /// <response code="400">Validation error, naming every refused tile</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game not found, or no finished Settlement with this id that the Player holds</response>
    /// <response code="409">Another save of the same order landed at the same time</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPut("{settlementId:int}/expansion-order")]
    [ProducesResponseType(typeof(ISettlementExpansionOrder), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 409)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> UpdateSettlementExpansionOrderAsync(
        [FromServices] IMediator mediator,
        int settlementId,
        [FromBody] UpdateSettlementExpansionOrderBody body,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<SettlementExpansionOrder> response = await mediator.Send(
            new UpdateSettlementExpansionOrderRequest(gameId, playerId, settlementId, body.Tiles!, body.ExcludedTiles!), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Recruit a Unit in one of the calling Player's finished Settlements, village or larger.
    /// </summary>
    /// <remarks>
    /// The Unit stands on the Settlement's own tile and cannot move until the Player's next Turn. It costs nothing yet. The size must be one the Unit's military organisation
    /// allows, and a ship can only be recruited beside water or on a large river.
    /// </remarks>
    /// <response code="201">The Unit was recruited</response>
    /// <response code="400">Validation error, or the Settlement cannot recruit this Unit at this size</response>
    /// <response code="403">The caller has not entered a game, or it is not their Turn</response>
    /// <response code="404">No finished Settlement with this id that the Player holds, or no such template that they may recruit</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("{settlementId:int}/units")]
    [ProducesResponseType(201)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> CreateUnitAsync(
        [FromServices] IMediator mediator,
        int settlementId,
        [FromBody] CreateUnitBody body,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new CreateUnitRequest(gameId, playerId, settlementId, body.UnitTemplateId, body.Troops), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Recruit a Command, with all of its Units, in one of the calling Player's finished Settlements, village or larger.
    /// </summary>
    /// <remarks>
    /// Each Unit is held to the same rules as one recruited on its own, and if any is refused none is recruited.
    /// </remarks>
    /// <response code="201">The Command was recruited</response>
    /// <response code="400">Validation error, or the Settlement cannot recruit one of these Units at its size</response>
    /// <response code="403">The caller has not entered a game, or it is not their Turn</response>
    /// <response code="404">No finished Settlement with this id that the Player holds, or a template that they may not recruit</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("{settlementId:int}/commands")]
    [ProducesResponseType(201)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> CreateCommandAsync(
        [FromServices] IMediator mediator,
        int settlementId,
        [FromBody] CreateCommandBody body,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        UnitToRecruit[] units = [.. body.Units.Select(unit => new UnitToRecruit(unit.UnitTemplateId, unit.Troops))];

        ServiceResultBase response = await mediator.Send(new CreateCommandRequest(gameId, playerId, settlementId, units), cancelToken);

        return response.ToActionResult();
    }
}
