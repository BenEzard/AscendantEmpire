using AscendantEmpire.Api.Utilities;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Maps.BattleMaps;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Handlers;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Handlers;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Handlers;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;
using AscendantEmpire.Application.Features.Maps.TileAssets.Handlers;
using AscendantEmpire.BackendContracts.Biomes;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.BackendContracts.MapResources.GetPlayerMapResources;
using AscendantEmpire.BackendContracts.TileAssets.GetPlayerTileAssets;
using AscendantEmpire.FrontendContracts;
using AscendantEmpire.FrontendContracts.Biomes.GetTileSupportLevels;
using AscendantEmpire.FrontendContracts.Biomes.GetTileSustenance;
using AscendantEmpire.FrontendContracts.CampaignMaps;
using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;
using AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;
using AscendantEmpire.FrontendContracts.TileAssets.GetPlayerTileAssets;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Api.Controllers;

[ApiController]
[Route("[controller]")]
// Every action here needs a game token: the game and player are read from the token's claims,
// not from the request. A user token (no game entered yet) is rejected by TryGetGameContext.
[Authorize]
public class CampaignMapController : ControllerBase
{
    /// <summary>
    /// Get the Player's view of the Campaign Map for the Game they have entered.
    /// </summary>
    /// <response code="200">Requested data returned for the Player</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game or Player not found</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("player")]
    [ProducesResponseType(typeof(IMapObservers), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetPlayerCampaignMapTilesAsync(
        [FromServices] IMediator mediator,
        [FromBody] GetPlayerCampaignMapDto request)
    {
        // Game and player come from the token, so the caller can't read someone else's fog of war. The body carries only how much of the map to load.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<IReadOnlyCollection<ObserverSight>> response = await mediator.Send(new GetPlayerCampaignMapRequest(
            gameId,
            playerId,
            request.LoadWholeMap));

        // The mapping is shared with the Force step endpoint, which answers with the same view of the map from where the Force now stands. Both
        // responses are merged into the same client-side tile cache, so they have to be shaped identically.
        return response.ToActionResult(contract => new DTObservers
        {
            Observers = contract.ToPresentation()
        });
    }

    /// <summary>
    /// [DEVELOPER TOOL] Hide the Player's view of the Campaign Map for the Game they have entered.
    /// </summary>
    /// <remarks>
    /// Returns the handler's result rather than swallowing it — the action has to be able to answer with the 403 from <c>TryGetGameContext</c>, and a failed
    /// clear used to come back as a bare 200.
    /// </remarks>
    /// <response code="200">Requested data returned for the Player</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game or Player not found</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("player/clear")]
    [ProducesResponseType(200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> HidePlayerCampaignMapAsync([FromServices] IMediator mediator)
    {
        // Game and player come from the token, so the caller can't clear someone else's fog of war. The action takes no body at all.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new HidePlayerCampaignMapRequest(gameId, playerId));

        return response.ToActionResult();
    }

    /// <summary>
    /// Get the Forage, Hunt, Fish and Fodder available to the Player on one tile of the Campaign Map.
    /// </summary>
    /// <remarks>
    /// Only disclosed for a tile in the Player's live sight; any other tile answers with <c>isObserved</c> false and no values. A null value means the resource does not exist in
    /// the tile's biome.
    /// </remarks>
    /// <response code="200">The tile's sustenance, as available to the Player</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game not found, or the tile is not on the map</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("player/tiles/{x:int}/{y:int}/sustenance")]
    [ProducesResponseType(typeof(ITileSustenance), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetTileSustenanceAsync(
        [FromServices] IMediator mediator,
        int x,
        int y,
        CancellationToken cancelToken)
    {
        // Game and player come from the token: a Player's sustenance values are their own, and so is their sight.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<TileSustenance> response = await mediator.Send(new GetTileSustenanceRequest(gameId, playerId, x, y), cancelToken);

        return response.ToActionResult(contract => new DTTileSustenance
        {
            IsObserved = contract.IsObserved,
            IsManaged = contract.IsManaged,
            Forage = contract.Forage,
            Hunt = contract.Hunt,
            Fish = contract.Fish,
            Fodder = contract.Fodder,
            Wood = contract.Wood,
            Stone = contract.Stone,
            Bone = contract.Bone,
            IndividualsFed = contract.IndividualsFed,
            IsTotalEstimated = contract.IsTotalEstimated,
            FoodSources = [.. contract.FoodSources.Select(source => new DTTileFoodContribution
            {
                Label = source.Label,
                IndividualsFed = source.IndividualsFed,
                IsEstimated = source.IsEstimated
            })],
            SupportLevel = contract.SupportLevel
        });
    }

    /// <summary>
    /// Get the battle map of one tile of the Campaign Map, as far as the Player knows it.
    /// </summary>
    /// <remarks>
    /// Marks what the Player's Units on it can see as explored. Unexplored tiles carry only their position, and an enemy is sent only under the Commands and lone Units that can see it.
    /// </remarks>
    /// <response code="200">The Player's view of the battle map</response>
    /// <response code="400">Validation error, or the battle map could not be read</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">The Player has no view of a battle map there, whether or not one exists</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("player/tiles/{x:int}/{y:int}/battle-map")]
    [ProducesResponseType(typeof(IPlayerBattleMapView), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetPlayerBattleMapAsync(
        [FromServices] IMediator mediator,
        int x,
        int y,
        CancellationToken cancelToken)
    {
        // Game and player come from the token: what a Player has explored and can see is their own.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<PlayerBattleMapView> response = await mediator.Send(new GetPlayerBattleMapRequest(gameId, playerId, x, y), cancelToken);

        return response.ToActionResult(contract => (IPlayerBattleMapView)contract);
    }

    /// <summary>
    /// Get the tiles of the Campaign Map whose battle map the Player can open.
    /// </summary>
    /// <response code="200">Every tile the Player has fought on, or an empty list</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("player/battle-maps")]
    [ProducesResponseType(typeof(IPlayerBattleMapTiles), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetPlayerBattleMapTilesAsync([FromServices] IMediator mediator, CancellationToken cancelToken)
    {
        // Game and player come from the token: where a Player has fought is theirs to know.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<PlayerBattleMapTiles> response = await mediator.Send(new GetPlayerBattleMapTilesRequest(gameId, playerId), cancelToken);

        return response.ToActionResult(contract => (IPlayerBattleMapTiles)contract);
    }

    /// <summary>
    /// Get whether each tile in the Player's live sight can feed the selected Forces, for the hover marker.
    /// </summary>
    /// <remarks>
    /// Asked once per selection, so hovering is a lookup rather than a request per tile. A tile's need is the selected Forces plus the Player's own Forces already on it.
    /// Tiles outside live sight, and tiles with food but nobody to feed, are left out. Turns are forecast with end-of-Round regrowth, for the Forces as they stand.
    /// The selected Forces are repeated in the query (<c>?forceIds=1&amp;forceIds=2</c>), and each must be one of the Player's own Forces.
    /// </remarks>
    /// <response code="200">The support level of each observed tile, for the selected Forces</response>
    /// <response code="400">Validation error, or a Force that is not the Player's</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game not found</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("player/tiles/support")]
    [ProducesResponseType(typeof(ITileSupportLevels), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetTileSupportLevelsAsync(
        [FromServices] IMediator mediator,
        [FromQuery] int[] forceIds,
        CancellationToken cancelToken)
    {
        // Game and player come from the token: the levels use the Player's own values, Forces and sight. Only the selection is the caller's to say.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<TileSupportLevels> response = await mediator.Send(new GetTileSupportLevelsRequest(gameId, playerId, forceIds), cancelToken);

        return response.ToActionResult(contract => new DTTileSupportLevels
        {
            Tiles = [.. contract.Tiles.Select(tile => new DTTileSupportLevelEntry
            {
                X = tile.X,
                Y = tile.Y,
                SupportLevel = tile.SupportLevel,
                Turns = tile.Turns
            })]
        });
    }

    /// <summary>
    /// Get the MapResources on the Player's Campaign Map.
    /// </summary>
    /// <remarks>
    /// Fetched once for the whole map so drawing a tile is a lookup. An instance the Player has not discovered is never included, nor is one on a tile they
    /// have never explored, nor an exhausted one on a tile in sight. A tile out of sight, where <c>isObserved</c> is false, carries what the Player last saw
    /// there, with no <c>estimatedQuantity</c>. Quantities are this Player's own estimate, never the true amount on the tile.
    /// <para>
    /// An entry names its type and its Assets by id; <c>types</c> and <c>assets</c> beside it say what each is called and what to draw for it, once each
    /// rather than once per tile.
    /// </para>
    /// </remarks>
    /// <response code="200">The MapResources visible to the Player</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game not found</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("player/map-resources")]
    [ProducesResponseType(typeof(IPlayerMapResources), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetPlayerMapResourcesAsync([FromServices] IMediator mediator, CancellationToken cancelToken)
    {
        // Game and player come from the token: what is visible is decided by this Player's own discoveries and their own sight.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<PlayerMapResources> response = await mediator.Send(new GetPlayerMapResourcesRequest(gameId, playerId), cancelToken);

        return response.ToActionResult(contract => new DTPlayerMapResources
        {
            Resources = [.. contract.Resources.Select(resource => new DTPlayerMapResourceEntry
            {
                X = resource.X,
                Y = resource.Y,
                Slot = resource.Slot,
                MapResourceTypeId = resource.MapResourceTypeId,
                IsObserved = resource.IsObserved,
                EstimatedQuantity = resource.EstimatedQuantity,
                AssetAmounts = [.. resource.AssetAmounts.Select(amount => new DTPlayerMapResourceAssetAmount
                {
                    AssetId = amount.AssetId,
                    EstimatedAmount = amount.EstimatedAmount
                })]
            })],
            Types = [.. contract.Types.Select(type => new DTPlayerMapResourceType
            {
                Id = type.Id,
                Code = type.Code,
                DisplayName = type.DisplayName,
                IconPath = type.IconPath,
                RequiredTechnologyName = type.RequiredTechnologyName
            })],
            Assets = [.. contract.Assets.Select(asset => new DTPlayerMapResourceAsset
            {
                Id = asset.Id,
                DisplayName = asset.DisplayName,
                IconPath = asset.IconPath
            })]
        });
    }

    /// <summary>
    /// Get the piles of dropped Assets the Player knows of on the Campaign Map.
    /// </summary>
    /// <remarks>
    /// Fetched once for the whole map so drawing a tile is a lookup. A pile on a tile in sight is reported as it is, and the Player remembers it; a pile on any
    /// other tile is reported as the Player last saw it, and one they never saw is not reported at all. <c>isObserved</c> says which. Each pile names its Asset
    /// by id; <c>assets</c> beside it says what each is called and what to draw for it.
    /// </remarks>
    /// <response code="200">The piles known to the Player</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">Game not found</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("player/tile-assets")]
    [ProducesResponseType(typeof(IPlayerTileAssets), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetPlayerTileAssetsAsync([FromServices] IMediator mediator, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResult<PlayerTileAssets> response = await mediator.Send(new GetPlayerTileAssetsRequest(gameId, playerId), cancelToken);

        return response.ToActionResult(contract => new DTPlayerTileAssets
        {
            Piles = [.. contract.Piles.Select(pile => new DTPlayerTileAssetEntry
            {
                X = pile.X,
                Y = pile.Y,
                AssetId = pile.AssetId,
                Quantity = pile.Quantity,
                IsObserved = pile.IsObserved
            })],
            Assets = [.. contract.Assets.Select(asset => new DTPlayerTileAssetDescription
            {
                Id = asset.Id,
                DisplayName = asset.DisplayName,
                IconPath = asset.IconPath
            })]
        });
    }
}
