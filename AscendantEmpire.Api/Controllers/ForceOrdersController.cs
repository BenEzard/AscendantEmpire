using AscendantEmpire.Api.Utilities;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.Application.Features.Diplomacy.Handlers;
using AscendantEmpire.Application.Features.ForceOrders.Classes;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.BackendContracts.ForceOrders.CancelForceActivity;
using AscendantEmpire.BackendContracts.ForceOrders.DeployForce;
using AscendantEmpire.BackendContracts.ForceOrders.Encounters;
using AscendantEmpire.BackendContracts.ForceOrders.GetForceContextActions;
using AscendantEmpire.BackendContracts.ForceOrders.InitiateBattle;
using AscendantEmpire.BackendContracts.ForceOrders.MakeContact;
using AscendantEmpire.BackendContracts.ForceOrders.MoveForces;
using AscendantEmpire.BackendContracts.ForceOrders.SetBattleMovementMode;
using AscendantEmpire.BackendContracts.ForceOrders.SetMovementMode;
using AscendantEmpire.BackendContracts.ForceOrders.SettleForce;
using AscendantEmpire.BackendContracts.ForceOrders.SplitBattleForce;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.BackendContracts.ForceOrders.StepBattleForce;
using AscendantEmpire.BackendContracts.ForceOrders.StepForce;
using AscendantEmpire.BackendContracts.ForceOrders.TakeResources;
using AscendantEmpire.FrontendContracts;
using AscendantEmpire.FrontendContracts.ForceOrders.CancelForceActivity;
using AscendantEmpire.FrontendContracts.ForceOrders.Encounters;
using AscendantEmpire.FrontendContracts.ForceOrders.GetForceContextActions;
using AscendantEmpire.FrontendContracts.ForceOrders.InitiateBattle;
using AscendantEmpire.FrontendContracts.ForceOrders.MakeContact;
using AscendantEmpire.FrontendContracts.ForceOrders.SetMovementMode;
using AscendantEmpire.FrontendContracts.ForceOrders.SettleForce;
using AscendantEmpire.FrontendContracts.ForceOrders.SplitForce;
using AscendantEmpire.FrontendContracts.ForceOrders.StepForce;
using AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AscendantEmpire.Api.Controllers;

[ApiController]
[Route("[controller]")]
// Every action here needs a game token: the game and player are read from the token's claims,
// not from the request. A user token (no game entered yet) is rejected by TryGetGameContext.
[Authorize]
public class ForceOrdersController : ControllerBase
{
    /// <summary>
    /// Order the Forces to move to a specific location on the map.
    /// </summary>
    /// <response code="201">Game successfully created</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("move")]
    [ProducesResponseType(201)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> MoveForcesAsync(
        [FromServices] IMediator mediator,
        [FromBody] MoveForcesDto request)
    {
        // Game and player come from the token, so the caller can't order someone else's Forces around. The body carries only which Force moves and where.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new MoveForceRequest(
            gameId,
            playerId,
            request.UnitInstanceId,
            request.XCoord,
            request.YCoord));

        return response.ToActionResult();
    }

    /// <summary>
    /// Step a Force one tile in one of the eight compass directions, and answer with what changed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A single immediate move, not a standing order: it is validated, applied and paid for within the request, so no <c>ForceOrder</c> is raised.
    /// The multi-turn pathfound order is <c>move</c> above.
    /// </para>
    /// <para>
    /// The response carries the Force's new position and movement points together with the player's refreshed view of the map, so the client can
    /// patch the tiles it already holds — the one the Force left, the one it arrived on, and any newly revealed by the move — rather than reloading.
    /// </para>
    /// <para>
    /// Naming any Unit of a Command steps the whole Command. If one of its Units cannot take the step, none does, and each Unit at fault is named.
    /// </para>
    /// <para>A refusal is a 400 whose message is written to be shown to the player as it stands: which tile, and why it cannot be entered.</para>
    /// </remarks>
    /// <response code="200">The Force moved. Returns its new position, its remaining movement, and the refreshed map view</response>
    /// <response code="400">Validation error, or the step was refused — impassable terrain, the wrong movement domain, or not enough movement</response>
    /// <response code="403">The caller has not entered a game, does not own the Force, or it is not their turn</response>
    /// <response code="404">The Force is not in this game, or the destination is not a tile on the map</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("step")]
    [ProducesResponseType(typeof(IStepForceResult), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> StepForceAsync(
        [FromServices] IMediator mediator,
        [FromBody] StepForceDto request,
        CancellationToken cancelToken)
    {
        // Game and player come from the token, so the caller can't step someone else's Forces. The body carries only which Force moves and which way.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<StepForceResult> response = await mediator.Send(
            new StepForceRequest(gameId, playerId, request.UnitInstanceId, request.Direction),
            cancelToken);

        return response.ToActionResult(contract => new DTStepForceResult
        {
            UnitInstanceId = contract.UnitInstanceId,
            XCoord = contract.XCoord,
            YCoord = contract.YCoord,
            CampaignMovementRemaining = contract.CampaignMovementRemaining,
            CampaignMovementPoints = contract.CampaignMovementPoints,
            StepCost = contract.StepCost,
            RiverMovementCost = contract.RiverMovementCost,
            StartedBattle = contract.StartedBattle,
            RiverCrossed = contract.RiverCrossed,
            RiverAlong = contract.RiverAlong,
            // Shaped exactly as the fog-of-war read's response, so the client merges both with the same code.
            Observers = contract.Observers.ToPresentation()
        });
    }

    /// <summary>
    /// Change how the given Forces travel on the campaign map, trading speed, hiding and spotting against each other.
    /// </summary>
    /// <remarks>
    /// It costs no movement and can be changed any number of times in a turn. Naming any Unit of a Command changes the whole Command, and either every Force changes or none does.
    /// </remarks>
    /// <response code="204">Every Force is in the new mode</response>
    /// <response code="400">Validation error, or the order was refused — a Force is in battle or building, or is too conspicuous for Stealth</response>
    /// <response code="403">The caller has not entered a game, does not own every Force, or it is not their turn</response>
    /// <response code="404">One or more of the Forces is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPut("movement-mode")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> SetMovementModeAsync([FromServices] IMediator mediator, [FromBody] SetMovementModeDto request, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new SetMovementModeRequest(gameId, playerId, request.UnitInstanceIds, request.MovementMode), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Get whether the caller's own selected Forces can use Stealth, and whether it would hide them yet.
    /// </summary>
    /// <param name="mediator">The mediator that dispatches the request.</param>
    /// <param name="id">One or more Force ids, repeated — <c>?id=1&amp;id=2</c>. Naming any Unit of a Command asks about the whole Command.</param>
    /// <param name="cancelToken">Cancels the request.</param>
    /// <response code="200">What the picker should say about Stealth</response>
    /// <response code="400">No Force was named</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">One or more of the Forces is not in this game, or does not belong to the caller</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("actions/movement-mode/options")]
    [ProducesResponseType(typeof(IMovementModeOptions), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetMovementModeOptionsAsync([FromServices] IMediator mediator, [FromQuery(Name = "id")] int[] id, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<MovementModeOptions> response = await mediator.Send(new GetMovementModeOptionsRequest(gameId, playerId, id ?? []), cancelToken);

        return response.ToActionResult(IMovementModeOptions (options) => options);
    }

    /// <summary>
    /// Get the context actions available to the selected Forces right now — what the toolbar should offer, and why anything offered is unavailable.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The player may have several Forces selected, and an action offered over a selection is a single order covering all of them. So every action
    /// is judged against every selected Force: it comes back enabled only when all of them can take it, disabled with the collected reasons when
    /// at least one of them could take it but cannot right now, and omitted entirely when none of them could ever take it.
    /// </para>
    /// <para>
    /// The same rules are re-checked when an action is actually executed, so the response is a rendering hint and never an authorisation.
    /// </para>
    /// </remarks>
    /// <param name="mediator">The mediator that dispatches the request.</param>
    /// <param name="id">
    /// One or more Force ids, repeated — <c>?id=1&amp;id=2</c>. Named simply <c>id</c> because a Force is a category rather than a type: every
    /// fielded Force is a Unit today so these are <c>UnitInstance</c> ids, but a Command is equally a Force and will arrive through this same
    /// parameter without a rename. Read it throughout as a Force instance id; see <c>docs/Terminology.md</c>.
    /// </param>
    /// <param name="cancelToken">Cancels the request.</param>
    /// <response code="200">The available actions, in their fixed display order</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">One or more of the selected Forces is not in this game, or does not belong to this player</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("actions")]
    [ProducesResponseType(typeof(IForceContextActionCollection), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetForceContextActionsAsync(
        [FromServices] IMediator mediator,
        [FromQuery(Name = "id")] int[] id,
        CancellationToken cancelToken)
    {
        // Game and player come from the token, so a caller can't enumerate the actions available to someone else's Forces.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<IReadOnlyCollection<ForceContextAction>> response = await mediator.Send(
            new GetForceContextActionsRequest(gameId, playerId, id ?? []),
            cancelToken);

        return response.ToActionResult(contract =>
        {
            return new DTForceContextActionCollection
            {
                Actions = [.. contract.Select(IForceContextAction (action) => new DTForceContextAction
                {
                    ActionType = action.ActionType,
                    Label = action.Label,
                    DisplayOrder = action.DisplayOrder,
                    IsEnabled = action.IsEnabled,
                    DisabledReasons = action.DisabledReasons,
                    ConfirmationMessage = action.ConfirmationMessage
                })]
            };
        });
    }

    // --- Settling -------------------------------------------------------------------------------------------------

    /// <summary>
    /// Consume a Force and found a settlement where it stood.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The payoff behind the Create Village and Establish Camp toolbar actions. The Force is consumed immediately and its people become the settlement's population; the
    /// settlement itself goes up over the next Turn or two, advancing at the end of each of the owner's Turns.
    /// </para>
    /// <para>
    /// One Force, not a selection. A settlement takes one name and one population, so founding one from several Forces at once would need a dialog that asked for both per
    /// Force; the client only offers the action for a single-Force selection.
    /// </para>
    /// <para>
    /// The tile is never sent: the settlement is founded where the Force is standing. The same rules the toolbar rendered the button from are re-run here against freshly
    /// loaded state, so a refusal's message is the strategy's own wording and is written to be shown to the player as it stands.
    /// </para>
    /// </remarks>
    /// <response code="200">The settlement was founded. Returns it, and the Structure now under construction on the tile</response>
    /// <response code="400">Validation error, or the order was refused — the name is blank, too long or taken, the tier cannot be founded, or the Force cannot settle where it stands</response>
    /// <response code="403">The caller has not entered a game, does not own the Force, or it is not their turn</response>
    /// <response code="404">The Force is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("settle")]
    [ProducesResponseType(typeof(ISettleForceResult), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> SettleForceAsync(
        [FromServices] IMediator mediator,
        [FromBody] SettleForceDto request,
        CancellationToken cancelToken)
    {
        // Game and player come from the token, so the caller can't settle someone else's Forces. The body carries only which Force, which tier, and what to call it.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<SettleForceResult> response = await mediator.Send(
            new SettleForceRequest(gameId, playerId, request.UnitInstanceId, request.Tier, request.Name),
            cancelToken);

        return response.ToActionResult(contract => new DTSettleForceResult
        {
            SettlementId = contract.SettlementId,
            StructureInstanceId = contract.StructureInstanceId,
            Name = contract.Name,
            Tier = contract.Tier,
            SettlerCount = contract.SettlerCount,
            XCoord = contract.XCoord,
            YCoord = contract.YCoord,
            CompletionPercent = contract.CompletionPercent,
            TurnsToComplete = contract.TurnsToComplete
        });
    }

    /// <summary>
    /// Cancel whatever a Force is engaged in, such as building a settlement, leaving it free to act.
    /// </summary>
    /// <remarks>
    /// What is lost depends on the activity, and is described by the action's confirmation message. Abandoning a settlement removes it and its Structure from the map.
    /// </remarks>
    /// <response code="200">The activity was cancelled. Returns the movement the Force has left and a message for the player</response>
    /// <response code="400">Validation error, or the Force is not doing anything that can be cancelled</response>
    /// <response code="403">The caller has not entered a game, does not own the Force, or it is not their turn</response>
    /// <response code="404">The Force is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("cancel-activity")]
    [ProducesResponseType(typeof(ICancelForceActivityResult), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> CancelForceActivityAsync(
        [FromServices] IMediator mediator,
        [FromBody] CancelForceActivityDto request,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<CancelForceActivityResult> response = await mediator.Send(
            new CancelForceActivityRequest(gameId, playerId, request.UnitInstanceId),
            cancelToken);

        return response.ToActionResult(contract => new DTCancelForceActivityResult
        {
            UnitInstanceId = contract.UnitInstanceId,
            CampaignMovementRemaining = contract.CampaignMovementRemaining,
            Message = contract.Message
        });
    }

    /// <summary>
    /// Attack the enemies sharing a tile with the given Forces, starting a battle there.
    /// </summary>
    /// <remarks>
    /// The player must have spotted an enemy on the tile, and every enemy Force there then defends. Where none is spotted the order is refused, in the same words whether the tile is empty or an
    /// enemy is hiding on it.
    /// </remarks>
    /// <response code="200">The battle began. Returns its id and the tile it is fought over</response>
    /// <response code="400">Validation error, or the order was refused — no spotted enemy, Forces on different tiles, a Force that is building, or a battle already under way</response>
    /// <response code="403">The caller has not entered a game, does not own every Force, or it is not their turn</response>
    /// <response code="404">One or more of the Forces is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("initiate-battle")]
    [ProducesResponseType(typeof(IInitiateBattleResult), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> InitiateBattleAsync(
        [FromServices] IMediator mediator,
        [FromBody] InitiateBattleDto request,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<InitiateBattleResult> response = await mediator.Send(
            new InitiateBattleRequest(gameId, playerId, request.UnitInstanceIds),
            cancelToken);

        return response.ToActionResult(contract => new DTInitiateBattleResult
        {
            BattleId = contract.BattleId,
            CampaignMapTileId = contract.CampaignMapTileId
        });
    }

    /// <summary>
    /// Introduce the caller to the peoples they have not met near the given Forces.
    /// </summary>
    /// <remarks>
    /// Contact is immediate and mutual. Everybody in reach is met at once, on the Forces' tile or beside it, unless only those sharing the tile were asked for. Where nobody new can be seen the order
    /// is refused, in the same words whether nobody is there or somebody is hiding.
    /// </remarks>
    /// <response code="200">The introductions were made. Returns the players met</response>
    /// <response code="400">Validation error, or the order was refused — nobody new in sight, Forces on different tiles, or a Force that is in battle</response>
    /// <response code="403">The caller has not entered a game, does not own every Force, or it is not their turn</response>
    /// <response code="404">One or more of the Forces is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("make-contact")]
    [ProducesResponseType(typeof(IMakeContactResult), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> MakeContactAsync(
        [FromServices] IMediator mediator,
        [FromBody] MakeContactDto request,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<MakeContactResult> response = await mediator.Send(
            new MakeContactRequest(gameId, playerId, request.UnitInstanceIds, request.OnlyOnSharedTile),
            cancelToken);

        return response.ToActionResult(contract => new DTMakeContactResult { IntroducedPlayerIds = contract.IntroducedPlayerIds });
    }

    /// <summary>
    /// Get the tiles where the caller shares ground with an enemy they have discovered and not yet decided about.
    /// </summary>
    /// <remarks>
    /// Empty outside the caller's own turn. Only enemies the caller has spotted are described, and a tile with a battle under way is left out.
    /// </remarks>
    /// <response code="200">The open encounters, one per tile</response>
    /// <response code="400">Validation error</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("encounters")]
    [ProducesResponseType(typeof(IReadOnlyCollection<IEncounter>), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetOpenEncountersAsync([FromServices] IMediator mediator, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<IReadOnlyCollection<Encounter>> response = await mediator.Send(new GetOpenEncountersRequest(gameId, playerId), cancelToken);

        return response.ToActionResult(IReadOnlyCollection<IEncounter> (contract) => [.. contract.Select(encounter => new DTEncounter
        {
            CampaignMapTileId = encounter.CampaignMapTileId,
            XCoord = encounter.XCoord,
            YCoord = encounter.YCoord,
            OwnUnitInstanceIds = encounter.OwnUnitInstanceIds,
            AttackingUnitInstanceIds = encounter.AttackingUnitInstanceIds,
            EnemyPlayerIds = encounter.EnemyPlayerIds,
            IsSpottedByEnemy = encounter.IsSpottedByEnemy,
            Options = encounter.Options
        })]);
    }

    /// <summary>
    /// Stay put beside the enemies on a tile, whether unseen or not, and stop being asked about them.
    /// </summary>
    /// <remarks>
    /// The answer covers every enemy Force the caller has spotted on the tile, for as long as each stays in their sight.
    /// </remarks>
    /// <response code="204">The answer was recorded</response>
    /// <response code="400">Validation error, or no spotted enemy is on the tile any more</response>
    /// <response code="403">The caller has not entered a game, or it is not their turn</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("encounters/answer")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> AnswerEncounterAsync(
        [FromServices] IMediator mediator,
        [FromBody] AnswerEncounterDto request,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new AnswerEncounterRequest(gameId, playerId, request.CampaignMapTileId), cancelToken);

        return response.ToActionResult();
    }

    // --- Splitting ------------------------------------------------------------------------------------------------

    /// <summary>
    /// Split a Force into several on the tile it stands on.
    /// </summary>
    /// <remarks>
    /// The body lists every Unit of the Force and the groups to divide them into. The split takes effect at once and uses all the movement of every Unit in the Force.
    /// </remarks>
    /// <response code="204">The Force was split</response>
    /// <response code="400">Validation error, or the order was refused — the groups are not a legal division, or the Force cannot split right now</response>
    /// <response code="403">The caller has not entered a game, does not own every Unit, or it is not their turn</response>
    /// <response code="404">A Unit is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("split-formations")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> SplitFormationsAsync(
        [FromServices] IMediator mediator,
        [FromBody] SplitFormationsDto request,
        CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new SplitFormationsRequest(gameId, playerId, request.UnitInstanceIds, request.Groups), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Get the officers of one of the caller's own Commands, who lead the Forces it is split into.
    /// </summary>
    /// <response code="200">The officers, with the troops each one leads. Empty for a Command of only unled Units</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">The Command is not in this game, or does not belong to the caller</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("actions/split-force/officers")]
    [ProducesResponseType(typeof(ISplitOfficers), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetSplitOfficersAsync([FromServices] IMediator mediator, [FromQuery] int commandId, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<SplitOfficers> response = await mediator.Send(new GetSplitOfficersRequest(gameId, playerId, commandId), cancelToken);

        return response.ToActionResult(ISplitOfficers (officers) => officers);
    }

    /// <summary>
    /// Divide a Command into groups for the Battle it is in, or put it back together.
    /// </summary>
    /// <remarks>
    /// The body lists the pieces of each group, which together hold everything of the Force still waiting to be deployed. It costs nothing, can be sent on anyone's turn and replaces the
    /// groups before it. The Command and its Units do not change.
    /// </remarks>
    /// <response code="204">The groups were saved</response>
    /// <response code="400">Validation error, the groups are not everything one Force has waiting in a Battle, or a Unit cannot be divided that way</response>
    /// <response code="403">The caller has not entered a game, or does not own every Unit</response>
    /// <response code="404">A Unit is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPut("battle-groups")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> SetBattleGroupsAsync([FromServices] IMediator mediator, [FromBody] SetBattleGroupsDto request, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new SetBattleGroupsRequest(gameId, playerId, request.Groups), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Put a Command, or one of its groups, onto the battle map.
    /// </summary>
    /// <remarks>
    /// Allowed only during the caller's own battle turn, on a free tile of the Force's own deployment area. It costs no movement and cannot be undone.
    /// </remarks>
    /// <response code="204">The Force is on the tile</response>
    /// <response code="400">Validation error, it is not the caller's battle turn, the Force is not one whole group waiting to be deployed, or the tile is taken or outside its area</response>
    /// <response code="403">The caller has not entered a game, or does not own the Force</response>
    /// <response code="404">The Force has been divided differently since the caller last read the battle map, or is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("deploy")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> DeployForceAsync([FromServices] IMediator mediator, [FromBody] DeployForceDto request, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new DeployForceRequest(gameId, playerId, request.BattleUnitIds, request.X, request.Y), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Step a deployed Command, or one of its groups, onto a neighbouring tile of the battle map.
    /// </summary>
    /// <remarks>
    /// Allowed only during the caller's own battle turn, onto a free tile inside the red border. For now it costs no movement and the ground never blocks it.
    /// </remarks>
    /// <response code="204">The Force is on the neighbouring tile. Read the battle map again for what it now sees</response>
    /// <response code="400">Validation error, it is not the caller's battle turn, the Force is not on the map, or the tile is taken or outside the border</response>
    /// <response code="403">The caller has not entered a game, or does not own the Force</response>
    /// <response code="404">The Force is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("battle-step")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> StepBattleForceAsync([FromServices] IMediator mediator, [FromBody] StepBattleForceDto request, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new StepBattleForceRequest(gameId, playerId, request.BattleUnitId, request.Direction), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Change how a deployed Command, or one of its groups, travels on the battle map.
    /// </summary>
    /// <remarks>
    /// Allowed only during the caller's own battle turn. It costs no movement and can be changed any number of times. The Command's other groups and its campaign mode are not changed.
    /// </remarks>
    /// <response code="204">The whole group is in the new mode</response>
    /// <response code="400">Validation error, it is not the caller's battle turn, the Force is not on the map, or it is too conspicuous for Stealth</response>
    /// <response code="403">The caller has not entered a game, or does not own the Force</response>
    /// <response code="404">The Force is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPut("battle-movement-mode")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> SetBattleMovementModeAsync([FromServices] IMediator mediator, [FromBody] SetBattleMovementModeDto request, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new SetBattleMovementModeRequest(gameId, playerId, request.BattleUnitId, request.MovementMode), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Split a deployed Force between its Units and their formations, onto the tiles around it.
    /// </summary>
    /// <remarks>
    /// Allowed only during the caller's own battle turn. One part stays, and each other part goes to a tile of its own. Every piece pays 1 movement point, and one that moves pays for its step as well.
    /// </remarks>
    /// <response code="204">The Force is split. Read the battle map again for what its parts now see</response>
    /// <response code="400">Validation error, it is not the caller's battle turn, the Force has changed, a Unit cannot pay or be cut that way, or a part cannot enter its tile</response>
    /// <response code="403">The caller has not entered a game, or does not own the Force</response>
    /// <response code="404">Part of the Force is no longer in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("battle-split")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> SplitBattleForceAsync([FromServices] IMediator mediator, [FromBody] SplitBattleForceDto request, CancellationToken cancelToken)
    {
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase response = await mediator.Send(new SplitBattleForceRequest(gameId, playerId, request.Parts), cancelToken);

        return response.ToActionResult();
    }

    // --- Taking resources -----------------------------------------------------------------------------------------

    /// <summary>
    /// Get what the selected Forces could pick up where they stand, and what each of them can do with it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A per-action detail endpoint: the list endpoint says only whether an action is available, and hanging a per-action payload off it would
    /// make every action's contract the union of every action's needs. See <c>docs/design/units/force-context-action-toolbar.md</c>.
    /// </para>
    /// <para>
    /// The tile's Assets are pooled across every MapResource there that yields them, since the dialog moves Assets rather than patches. Quantities are this player's
    /// own fuzzed estimates where the resource's type carries a fuzzy range, which each line says — the true quantity never leaves the server.
    /// </para>
    /// </remarks>
    /// <param name="mediator">The mediator that dispatches the request.</param>
    /// <param name="id">
    /// One or more Force ids, repeated — <c>?id=1&amp;id=2</c>. Named simply <c>id</c> for the same reason <c>GET actions</c> names it that: a Force is a category rather
    /// than a type, so these are <c>UnitInstance</c> ids today and will be Command ids too without a rename.
    /// </param>
    /// <param name="cancelToken">Cancels the request.</param>
    /// <response code="200">What is on the tile and what each selected Force is carrying. An empty asset list where nothing is takeable</response>
    /// <response code="400">Validation error, or the selected Forces are not all on one tile</response>
    /// <response code="403">The caller has not entered a game</response>
    /// <response code="404">One or more of the selected Forces is not in this game, or does not belong to this player</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("actions/take-resources/options")]
    [ProducesResponseType(typeof(ITakeResourcesOptions), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetTakeResourcesOptionsAsync(
        [FromServices] IMediator mediator,
        [FromQuery(Name = "id")] int[] id,
        CancellationToken cancelToken)
    {
        // Game and player come from the token, so a caller cannot read what someone else's Forces are standing on.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<TakeResourcesOptions> response = await mediator.Send(
            new GetTakeResourcesOptionsRequest(gameId, playerId, id ?? []),
            cancelToken);

        return response.ToActionResult(contract => new DTTakeResourcesOptions
        {
            DropsIntoSettlement = contract.DropsIntoSettlement,
            TileAssets = [.. contract.TileAssets.Select(ITakeResourcesTileAsset (asset) => new DTTakeResourcesTileAsset
            {
                AssetId = asset.AssetId,
                AssetDisplayName = asset.AssetDisplayName,
                IconPath = asset.IconPath,
                Quantity = asset.Quantity,
                CarryingWeight = asset.CarryingWeight,
                IsEstimate = asset.IsEstimate
            })],
            Forces = [.. contract.Forces.Select(ITakeResourcesForceState (force) => new DTTakeResourcesForceState
            {
                UnitInstanceId = force.UnitInstanceId,
                DisplayName = force.DisplayName,
                UnitTemplateId = force.UnitTemplateId,
                HealthyCount = force.HealthyCount,
                InjuredCount = force.InjuredCount,
                InitialStrength = force.InitialStrength,
                CampaignMovementRemaining = force.CampaignMovementRemaining,
                CampaignMovementPoints = force.CampaignMovementPoints,
                TurnRemaining = force.TurnRemaining,
                CarryingCapacity = force.CarryingCapacity,
                CarryingCapacityPerIndividual = force.CarryingCapacityPerIndividual,
                Carrying = [.. force.Carrying.Select(ToAssetStack)]
            })]
        });
    }

    /// <summary>
    /// Redistribute what the Forces on a tile are carrying: off the MapResources under their feet, between each other, or out of their holds.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The payoff behind the Manage Cargo toolbar action. The body says what each Force should finish holding, and the server works out the rest: a Force holding less
    /// than it did funds the Forces holding more, whatever is still wanted comes off the tile's piles and then its MapResources, and whatever is left over is dropped -
    /// banked in the player's own Settlement's territory, returned to a MapResource yielding only that Asset, or left on the tile as a pile.
    /// </para>
    /// <para>
    /// A short patch is divided in ascending Force id — first come, first served — so a plan built against a flattering estimate leaves the later Forces short, and each
    /// is told what it did not get. Picking up or receiving costs a Force its whole turn; giving and dropping are free, and a Force that came away with nothing pays
    /// nothing.
    /// </para>
    /// <para>
    /// The tile is never sent: the resources are taken where the Forces are standing. The same rules the toolbar rendered the button from are re-run here against freshly
    /// loaded state, for the Forces about to receive something, so a refusal's message is the strategy's own wording and is written to be shown to the player as it stands.
    /// </para>
    /// </remarks>
    /// <response code="200">The order was carried out. Returns what each Force came away with, what it cost the tile, and where what was dropped went</response>
    /// <response code="400">Validation error, or the order was refused — a hold is overloaded, the forces are not on one tile, or they cannot take right now</response>
    /// <response code="403">The caller has not entered a game, does not own one of the Forces, or it is not their turn</response>
    /// <response code="404">One or more of the Forces is not in this game</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("take-resources")]
    [ProducesResponseType(typeof(ITakeResourcesResult), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 403)]
    [ProducesResponseType(typeof(IApiErrorResult), 404)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> TakeResourcesAsync(
        [FromServices] IMediator mediator,
        [FromBody] TakeResourcesDto request,
        CancellationToken cancelToken)
    {
        // Game and player come from the token, so the caller can't load someone else's Forces. The body carries only the plan.
        if (!this.TryGetGameContext(out int gameId, out int playerId, out IActionResult? contextError))
        {
            return contextError!;
        }

        ServiceResultBase.ServiceResult<TakeResourcesResult> response = await mediator.Send(
            new TakeResourcesRequest(
                gameId,
                playerId,
                [
                    // Null-coalesced because a body sending either collection as an explicit null overwrites the DTO's own empty default, and the plan is
                    // enumerated here rather than passed through to the validator.
                    .. (request.Forces ?? []).Select(plan => new TakeResourcesPlannedForce(
                        plan.UnitInstanceId,
                        [.. (plan.Carrying ?? []).Select(line => new TakeResourcesPlannedAsset(line.AssetId, line.Quantity))]))
                ]),
            cancelToken);

        return response.ToActionResult(contract => new DTTakeResourcesResult
        {
            XCoord = contract.XCoord,
            YCoord = contract.YCoord,
            Forces = [.. contract.Forces.Select(ITakeResourcesForceOutcome (outcome) => new DTTakeResourcesForceOutcome
            {
                UnitInstanceId = outcome.UnitInstanceId,
                DisplayName = outcome.DisplayName,
                SpentTurn = outcome.SpentTurn,
                Gained = [.. outcome.Gained.Select(ToAssetLine)],
                GaveAway = [.. outcome.GaveAway.Select(ToAssetLine)],
                Shortfall = [.. outcome.Shortfall.Select(ToAssetLine)]
            })],
            Resources = [.. contract.Resources.Select(ITakeResourcesResourceOutcome (resource) => new DTTakeResourcesResourceOutcome
            {
                MapResourceInstanceId = resource.MapResourceInstanceId,
                DisplayName = resource.DisplayName,
                UnitsTaken = resource.UnitsTaken,
                IsExhausted = resource.IsExhausted
            })],
            Dropped = [.. contract.Dropped.Select(ToAssetLine)],
            Banked = [.. contract.Banked.Select(ToAssetLine)],
            Returned = [.. contract.Returned.Select(ToAssetLine)]
        });
    }

    /// <summary>
    /// Presents one Asset line of the order's result, so what arrived, what was handed over and what went nowhere are shaped identically.
    /// </summary>
    private static ITakeResourcesAssetLine ToAssetLine(TakeResourcesAssetLine line)
    {
        return new DTTakeResourcesAssetLine
        {
            AssetId = line.AssetId,
            AssetDisplayName = line.AssetDisplayName,
            Amount = line.Amount
        };
    }

    /// <summary>
    /// Presents one stack of the options read, so a hold's contents and the tile's own Assets are shaped identically.
    /// </summary>
    private static ITakeResourcesAssetStack ToAssetStack(TakeResourcesAssetStack stack)
    {
        return new DTTakeResourcesAssetStack
        {
            AssetId = stack.AssetId,
            AssetDisplayName = stack.AssetDisplayName,
            IconPath = stack.IconPath,
            Quantity = stack.Quantity,
            CarryingWeight = stack.CarryingWeight
        };
    }
}
