using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Classes;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartTurn;

/// <summary>
/// Starts a Battle on every tile where the Player's Forces and an enemy's have spotted each other and the Player is the one to attack.
/// </summary>
/// <remarks>
/// <para>
/// Mutual spotting starts a Battle on its own; see "Spotting and battle" in <c>docs/design/campaign-map/vision.md</c>. Who attacks is <see cref="MutualSpottingRules"/>: the Force spotted first
/// defends. The Battle begins at the start of the attacker's Turn rather than at the start of the Round, because commencing one records its history against an open Turn, and the start of a
/// Round is inside nobody's. A defender whose Turn comes first may walk away before then.
/// </para>
/// <para>
/// Every Force of the attacking Player on the tile attacks, and every other Force on it defends, whether spotted or not; each side's <c>HadSightAtCommencement</c> records what it could see.
/// The battle map edges are decided by the step that brought the attacking Force onto the tile, or North when it has none (it was created there).
/// </para>
/// <para>
/// A Battle that cannot be started is logged and skipped rather than failing the pipeline, which would leave the Player unable to take their Turn; the next Turn tries again. Each Battle is
/// commenced on its own context, since a failed commencement leaves its context unusable.
/// </para>
/// <para>
/// Writes on its own connection, so it relies on the opened Turn already being committed. It is, except when a Game starts, where the first Round runs inside the caller's transaction; no two
/// Players' starting Forces share a tile, so nothing is found to commence there.
/// </para>
/// </remarks>
internal class CommenceMutuallySpottedBattles(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IMediator mediator,
    ISpottedForceReader spottedForceReader,
    IBattleEngagementService battleEngagementService,
    ILogger<CommenceMutuallySpottedBattles> logger) : IStartCampaignTurnProcess
{
    /// <summary>
    /// The battle map edges for an attacker with no step onto the tile to place it by.
    /// </summary>
    private const MoveDirection _DEFAULT_ENTRY_DIRECTION = MoveDirection.North;

    public string ItemName => "Commence Mutually Spotted Battles";

    public int ExecutionOrder => (int)StartCampaignTurnProcessOrder.CommenceMutuallySpottedBattles;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.PlayerId is null || context.PlayerTurnId is null)
        {
            string error = $"{ItemName} was given a start-of-Turn context with no Player Id or Player Turn Id for Game Id {context.GameId}.";
            logger.LogError("{Error}", error);

            return error;
        }

        int playerId = context.PlayerId.Value;

        IReadOnlyCollection<TileBattle> battles = await FindBattlesToCommenceAsync(context.GameId, playerId);

        if (battles.Count == 0)
        {
            return string.Empty;
        }

        ServiceResult<IReadOnlyCollection<GameContext>> gameInfoResult = await mediator.Send(new GetGameContextRequest(context.GameId, playerId));

        if (gameInfoResult.HasSucceeded == false || gameInfoResult.SuccessValue is not { Count: > 0 })
        {
            logger.LogWarning(
                "Mutually spotted Battles for Player Id {PlayerId} in Game Id {GameId} were not started: the game info could not be read. Errors: {Errors}",
                playerId,
                context.GameId,
                string.Join("; ", gameInfoResult.Errors));

            return string.Empty;
        }

        GameContext gameInfo = gameInfoResult.SuccessValue.First();

        foreach (TileBattle battle in battles)
        {
            await CommenceAsync(context, playerId, battle, gameInfo);
        }

        return string.Empty;
    }

    /// <summary>
    /// The tiles holding a Force of the Player and no Battle under way, where mutual spotting makes the Player the attacker.
    /// </summary>
    private async Task<IReadOnlyCollection<TileBattle>> FindBattlesToCommenceAsync(int gameId, int playerId)
    {
        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync();

        List<int> tileIds = await db.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == gameId && unit.PlayerId == playerId && unit.HealthyCount + unit.InjuredCount > 0 && unit.BattleMapTileId == null)
            .Where(unit => !db.Battles.Any(battle => battle.GameId == gameId && battle.CampaignMapTileId == unit.CampaignMapTileId && battle.ConcludedAtRoundNumber == null))
            .Select(unit => unit.CampaignMapTileId)
            .Distinct()
            .ToListAsync();

        if (tileIds.Count == 0)
        {
            return [];
        }

        var unitsOnTiles = await db.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == gameId && tileIds.Contains(unit.CampaignMapTileId) && unit.HealthyCount + unit.InjuredCount > 0 && unit.BattleMapTileId == null)
            .Select(unit => new { unit.Id, unit.PlayerId, unit.CommandId, unit.CampaignMapTileId })
            .ToListAsync();

        var contestedTiles = unitsOnTiles
            .GroupBy(unit => unit.CampaignMapTileId)
            .Where(tile => tile.Select(unit => unit.PlayerId).Distinct().Count() > 1)
            .ToList();

        if (contestedTiles.Count == 0)
        {
            return [];
        }

        int[] playerIds = [.. contestedTiles.SelectMany(tile => tile.Select(unit => unit.PlayerId)).Distinct()];
        ForceKey[] forces = [.. contestedTiles.SelectMany(tile => tile.Select(unit => ForceKey.Of(unit.Id, unit.CommandId))).Distinct()];

        IReadOnlyCollection<PlayerSpottedForce> rows = await spottedForceReader.GetSpottedRowsAsync(db, gameId, playerIds, forces);

        List<ForceSpotting> spottings = [.. rows.Select(row => new ForceSpotting(row.PlayerId, SpottedForceReader.KeyOf(row), row.SpottedAtRound, row.SpottedOnPlayerTurnId, row.SpottedAtTurnSequence))];

        List<TileBattle> battles = [];

        foreach (var tile in contestedTiles.OrderBy(tile => tile.Key))
        {
            List<TileForce> tileForces = [.. tile.Select(unit => new TileForce(ForceKey.Of(unit.Id, unit.CommandId), unit.PlayerId))];

            MutualSpottingBattle? battle = MutualSpottingRules.FindBattle(tileForces, spottings);

            if (battle is null || battle.AttackerPlayerId != playerId)
            {
                continue;
            }

            int[] attackingForceUnitIds = [.. tile.Where(unit => ForceKey.Of(unit.Id, unit.CommandId) == battle.AttackingForce).Select(unit => unit.Id)];

            battles.Add(new TileBattle(tile.Key, battle, [.. tile.Select(unit => unit.Id)], attackingForceUnitIds));
        }

        return battles;
    }

    /// <summary>
    /// Starts one Battle on its own context: every Force of the Player on the tile attacks, every other Force defends.
    /// </summary>
    private async Task CommenceAsync(TurnPipelineContextData context, int playerId, TileBattle tileBattle, GameContext gameInfo)
    {
        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync();

        // Tracked, because each starting battle tile is written onto them.
        List<UnitInstance> units = await db.UnitInstances
            .Where(unit => unit.GameId == context.GameId && tileBattle.UnitIds.Contains(unit.Id))
            .ToListAsync();

        List<UnitInstance> attackers = [.. units.Where(unit => unit.PlayerId == playerId)];
        List<UnitInstance> defenders = [.. units.Where(unit => unit.PlayerId != playerId)];

        MoveDirection entryDirection = await GetEntryDirectionAsync(db, context.GameId, tileBattle, gameInfo);

        ServiceResult<int> battleResult = await battleEngagementService.CommenceAsync(
            db,
            new BattleEngagement
            {
                GameId = context.GameId,
                Attackers = attackers,
                Defenders = defenders,
                CampaignMapTileId = tileBattle.CampaignMapTileId,
                StepDirection = entryDirection,
                RoundNumber = context.CurrentRoundNumber,
                PlayerTurnId = context.PlayerTurnId!.Value
            });

        if (battleResult.HasSucceeded == false)
        {
            logger.LogWarning(
                "A Battle between mutually spotted Forces on Campaign Map Tile Id {CampaignMapTileId} in Game Id {GameId} could not be started for Player Id {PlayerId}; it will be tried again next Turn. Errors: {Errors}",
                tileBattle.CampaignMapTileId,
                context.GameId,
                playerId,
                string.Join("; ", battleResult.Errors));

            return;
        }

        logger.LogInformation(
            "Mutually spotted Forces on Campaign Map Tile Id {CampaignMapTileId} in Game Id {GameId} started Battle Id {BattleId}: Player Id {AttackerPlayerId} attacks, {DefendingForce} spotted first and defends.",
            tileBattle.CampaignMapTileId,
            context.GameId,
            battleResult.SuccessValue,
            playerId,
            tileBattle.Battle.DefendingForce);
    }

    /// <summary>
    /// The direction of the step that brought the attacking Force onto the tile, read from its latest <c>Moved</c> row there.
    /// </summary>
    private static async Task<MoveDirection> GetEntryDirectionAsync(AscendantEmpireContext db, int gameId, TileBattle tileBattle, GameContext gameInfo)
    {
        int? fromTileId = await db.MovementHistory
            .AsNoTracking()
            .Where(row => row.GameId == gameId
                && tileBattle.AttackingForceUnitIds.Contains(row.UnitInstanceId)
                && row.EventType == ForceHistoryEventType.Moved
                && row.CampaignMapTileId == tileBattle.CampaignMapTileId)
            .OrderByDescending(row => row.PlayerTurnId)
            .ThenByDescending(row => row.TurnSequence)
            .Select(row => row.FromCampaignMapTileId)
            .FirstOrDefaultAsync();

        if (fromTileId is null)
        {
            return _DEFAULT_ENTRY_DIRECTION;
        }

        var tiles = await db.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == gameId && (tile.CampaignMapId == fromTileId || tile.CampaignMapId == tileBattle.CampaignMapTileId))
            .Select(tile => new { tile.CampaignMapId, tile.XCoord, tile.YCoord })
            .ToListAsync();

        var from = tiles.SingleOrDefault(tile => tile.CampaignMapId == fromTileId);
        var to = tiles.SingleOrDefault(tile => tile.CampaignMapId == tileBattle.CampaignMapTileId);

        if (from is null || to is null)
        {
            return _DEFAULT_ENTRY_DIRECTION;
        }

        bool isStep = MapDirections.TryGetStepDirection(
            new Coord(from.XCoord, from.YCoord),
            new Coord(to.XCoord, to.YCoord),
            gameInfo.MapWidth,
            gameInfo.MapHeight,
            gameInfo.HasHorizontalWrapping,
            gameInfo.HasVerticalWrapping,
            out MoveDirection direction);

        return isStep ? direction : _DEFAULT_ENTRY_DIRECTION;
    }

    /// <param name="UnitIds">Every Unit on the tile, of every Player.</param>
    /// <param name="AttackingForceUnitIds">The Units of the Force whose step onto the tile places the attackers.</param>
    private sealed record TileBattle(int CampaignMapTileId, MutualSpottingBattle Battle, int[] UnitIds, int[] AttackingForceUnitIds);
}
