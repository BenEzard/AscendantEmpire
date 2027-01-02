using System.Text.Json;

using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.BattleActions;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.BattleMaps;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Domain.Enums.UnitDesigns;
using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Tests for a Player's read of a battle map: what they explore by looking, and what they are told.
/// </summary>
/// <remarks>
/// <para>
/// On SQL Server because the read explores with <c>ExecuteUpdateAsync</c>, which the in-memory provider cannot run.
/// </para>
/// <para>
/// The map is written by hand: level desert, which holds no trees. Every Unit has a range of <see cref="_RANGE"/>, so on that ground it sees a plain square.
/// </para>
/// </remarks>
[TestFixture]
internal class GetPlayerBattleMapHandlerTests : GameSqlServerTestBase
{
    private const int _SIZE = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE;
    private const int _RANGE = TestGameSettings.BATTLEFIELD_SIGHT_MULTIPLIER;
    private const int _SQUARE_SEEN = ((2 * _RANGE) + 1) * ((2 * _RANGE) + 1);
    private const int _FIRST_BATTLE_TILE_ID = 10_000;
    private const int _OTHER_FIRST_BATTLE_TILE_ID = 20_000;
    private const long _SIGHT_OF_ONE = 1_000;

    private int _gameId;
    private int _playerId;
    private int _enemyPlayerId;
    private int _playerTurnId;
    private int _settlerTemplateId;
    private int _tileId;
    private int _otherTileId;
    private int _battleMapIndexId;
    private int _battleId;

    private CapturingLogger<GetPlayerBattleMapHandler> _logger = null!;

    [SetUp]
    public async Task SetUpBattleMapAsync()
    {
        _logger = new CapturingLogger<GetPlayerBattleMapHandler>();

        await SeedGameAsync(mapWidth: 4, mapHeight: 4, numberOfPlayers: 2);

        ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Battle Map Game", NumberOfPlayers: 2, BattleMapSize: _SIZE, GenerationSeed: 7),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        _gameId = setupResult.SuccessValue;
        _playerTurnId = await OpenFirstPlayerTurnAsync(_gameId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int[] playerIds = await context.Players.Where(player => player.GameId == _gameId).OrderBy(player => player.Id).Select(player => player.Id).ToArrayAsync();
        (_playerId, _enemyPlayerId) = (playerIds[0], playerIds[1]);

        _settlerTemplateId = await context.UnitTemplates.Where(template => template.Code == "SETTLER").Select(template => template.Id).SingleAsync();
        await SetSightAsync(context, _SIGHT_OF_ONE);

        _tileId = await TileIdAsync(context, x: 2, y: 2);
        _otherTileId = await TileIdAsync(context, x: 3, y: 3);
        _battleMapIndexId = await AddBattleMapAsync(context, _tileId, _FIRST_BATTLE_TILE_ID, _SIZE);

        Battle battle = new() { GameId = _gameId, CampaignMapTileId = _tileId, CommencedAtRoundNumber = 1, RowVersion = [] };
        context.Battles.Add(battle);
        await context.SaveChangesAsync();
        _battleId = battle.Id;
    }

    [Test, Description("Looking at the map explores what the Player's Units see: those tiles come back with their ground, and are remembered as seen this Turn.")]
    public async Task ShouldExploreWhatItsUnitsSeeAsync()
    {
        await AddUnitAsync(_playerId, x: 4, y: 9);

        PlayerBattleMapView view = await ReadAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        List<PlayerBattleMap> explored = await verify.PlayerBattleMaps.Where(row => row.PlayerId == _playerId && row.FirstSeenOnTurnId != null).ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ExploredTiles(view), Is.EquivalentTo(SquareAround(4, 9)));
            Assert.That(view.Tiles.Where(tile => tile.BiomeTypeId != null), Has.All.Matches<IPlayerBattleMapTile>(tile =>
                tile.BiomeTypeId == BiomeType.Desert && tile.AltitudeLevel == 0 && tile.HasTree == false));

            Assert.That(explored.Select(row => (row.XCoord, row.YCoord)), Is.EquivalentTo(SquareAround(4, 9)));
            Assert.That(explored, Has.All.Matches<PlayerBattleMap>(row =>
                row.BiomeTypeId == BiomeType.Desert && row.AltitudeLevel == 0 && row.FirstSeenOnTurnId == _playerTurnId && row.LastSeenOnTurnId == _playerTurnId));
            Assert.That(await verify.PlayerBattleMaps.AnyAsync(row => row.PlayerId == _enemyPlayerId && row.FirstSeenOnTurnId != null), Is.False, "Only the reader explores.");
        }
    }

    [Test, Description("Unexplored tiles are sent as positions and nothing else, so the client never holds what the Player should not know.")]
    public async Task ShouldSendNothingAboutUnexploredGroundAsync()
    {
        await AddUnitAsync(_playerId, x: 4, y: 9);

        PlayerBattleMapView view = await ReadAsync();
        HashSet<(int X, int Y)> seen = [.. SquareAround(4, 9)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.Size, Is.EqualTo(_SIZE));
            Assert.That(view.Tiles.Select(tile => (tile.X, tile.Y)), Is.EqualTo(Enumerable.Range(0, _SIZE * _SIZE).Select(position => (position % _SIZE, position / _SIZE))));
            Assert.That(view.Tiles.Where(tile => !seen.Contains((tile.X, tile.Y))), Has.All.Matches<IPlayerBattleMapTile>(tile =>
                tile.BiomeTypeId == null && tile.AltitudeLevel == null && tile.HasTree == null));
        }
    }

    [Test, Description("Ground stays explored once the Unit that saw it has moved on, but is no longer watched.")]
    public async Task ShouldKeepExploredGroundOnceUnwatchedAsync()
    {
        int unitId = await AddUnitAsync(_playerId, x: 4, y: 9);
        await ReadAsync();

        int laterTurnId;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await context.BattleUnits.Where(unit => unit.UnitInstanceId == unitId).ExecuteUpdateAsync(set => set.SetProperty(unit => unit.BattleMapTileId, (int?)BattleTileId(12, 9)));
            laterTurnId = await OpenNextTurnAsync(context);
        }

        PlayerBattleMapView view = await ReadAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        PlayerBattleMap first = await verify.PlayerBattleMaps.SingleAsync(row => row.PlayerId == _playerId && row.BattleMapId == BattleTileId(4, 9));
        PlayerBattleMap second = await verify.PlayerBattleMaps.SingleAsync(row => row.PlayerId == _playerId && row.BattleMapId == BattleTileId(12, 9));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ExploredTiles(view), Is.EquivalentTo(SquareAround(4, 9).Concat(SquareAround(12, 9))));
            Assert.That(WatchedBy(view.Observers.Single()), Is.EquivalentTo(SquareAround(12, 9)));
            Assert.That((first.FirstSeenOnTurnId, first.LastSeenOnTurnId), Is.EqualTo(((int?)_playerTurnId, (int?)_playerTurnId)));
            Assert.That(second.FirstSeenOnTurnId, Is.EqualTo(laterTurnId));
        }
    }

    [Test, Description("Ground seen again keeps the Turn it was first seen in, and moves on the Turn it was last seen in.")]
    public async Task ShouldKeepTheTurnGroundWasFirstSeenInAsync()
    {
        await AddUnitAsync(_playerId, x: 4, y: 9);
        await ReadAsync();

        int laterTurnId;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            laterTurnId = await OpenNextTurnAsync(context);
        }

        await ReadAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        PlayerBattleMap row = await verify.PlayerBattleMaps.SingleAsync(row => row.PlayerId == _playerId && row.BattleMapId == BattleTileId(4, 9));

        Assert.That((row.FirstSeenOnTurnId, row.LastSeenOnTurnId), Is.EqualTo(((int?)_playerTurnId, (int?)laterTurnId)));
    }

    [Test, Description("Units in one Command share what they watch, and share it with nobody else.")]
    public async Task ShouldShareWatchedGroundWithinACommandOnlyAsync()
    {
        int commandId = await AddCommandAsync();
        int otherCommandId = await CommandIdOfAsync(await AddUnitAsync(_playerId, x: 4, y: 9));
        await AddUnitAsync(_playerId, x: 12, y: 9, commandId);
        await AddUnitAsync(_playerId, x: 13, y: 9, commandId);

        PlayerBattleMapView view = await ReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.Observers.Select(observer => (observer.RecordType, observer.Id)), Is.EquivalentTo(new[] { (RecordType.Command, otherCommandId), (RecordType.Command, commandId) }));
            Assert.That(WatchedBy(view.Observers.Single(observer => observer.Id == otherCommandId)), Is.EquivalentTo(SquareAround(4, 9)));
            Assert.That(WatchedBy(view.Observers.Single(observer => observer.Id == commandId)), Is.EquivalentTo(SquareAround(12, 9).Union(SquareAround(13, 9))));
        }
    }

    [Test, Description("Dividing a Command for a battle does not divide what it sees: its groups share one view.")]
    public async Task ShouldShareWatchedGroundBetweenGroupsOfACommandAsync()
    {
        int commandId = await AddCommandAsync();
        await AddUnitAsync(_playerId, x: 4, y: 9, commandId);
        int detachedUnitId = await AddUnitAsync(_playerId, x: 12, y: 9, commandId);
        await SetBattleGroupNumberAsync(detachedUnitId, 1);

        PlayerBattleMapView view = await ReadAsync();
        IBattleMapObserver observer = view.Observers.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((observer.RecordType, observer.Id), Is.EqualTo((RecordType.Command, commandId)));
            Assert.That(WatchedBy(observer), Is.EquivalentTo(SquareAround(4, 9).Union(SquareAround(12, 9))));
            Assert.That(view.Units.Single(unit => unit.UnitInstanceId == detachedUnitId).BattleGroupNumber, Is.EqualTo(1));
        }
    }

    [Test, Description("Pieces of one Unit stand separately but share what they see, because they are all in its Command.")]
    public async Task ShouldShareWatchedGroundBetweenPiecesOfALoneUnitAsync()
    {
        int unitId = await AddUnitAsync(_playerId, x: 4, y: 9);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.BattleUnits.Add(new BattleUnit { BattleId = _battleId, UnitInstanceId = unitId, BattleGroupNumber = 1, BattleMapTileId = BattleTileId(12, 9), Size = 20, HealthyCount = 15 });
            await context.SaveChangesAsync();
        }

        PlayerBattleMapView view = await ReadAsync();
        IBattleMapObserver observer = view.Observers.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((observer.RecordType, observer.Id), Is.EqualTo((RecordType.Command, await CommandIdOfAsync(unitId))));
            Assert.That(WatchedBy(observer), Is.EquivalentTo(SquareAround(4, 9).Union(SquareAround(12, 9))));
            Assert.That(view.Units.Select(unit => (unit.UnitInstanceId, unit.InitialStrength, unit.HealthyTroops)), Is.EquivalentTo(new[] { (unitId, 50, 50), (unitId, 20, 15) }));
            Assert.That(view.Units.Select(unit => unit.Id), Is.Unique);
        }
    }

    [Test, Description("A waiting Unit is sent with its Command, the Player's own name for it and its group, which is what the deployment panel lists it by.")]
    public async Task ShouldSendTheGroupOfAnUndeployedUnitAsync()
    {
        await AddLaneAsync(_playerId, isCompleted: false);
        int commandId = await AddCommandAsync();
        int unitId = await AddUnitAsync(_playerId, battleTileId: null, commandId: commandId);
        await SetBattleGroupNumberAsync(unitId, 2);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await context.Commands.Where(command => command.Id == commandId).ExecuteUpdateAsync(set => set.SetProperty(command => command.Name, "Vanguard"));
        }

        IUndeployedUnit undeployed = (await ReadAsync()).UndeployedUnits.Single();

        Assert.That((undeployed.UnitInstanceId, undeployed.CommandId, undeployed.ForceName, undeployed.BattleGroupNumber), Is.EqualTo((unitId, commandId, "Vanguard", (int?)2)));
    }

    [Test, Description("A Unit is sent with its whole Force's name, on the map or waiting, counting its Command's other Units wherever they are but not those wiped out.")]
    public async Task ShouldSendTheNameOfTheWholeForceAsync([Values] bool isDeployed, [Values] bool isOtherUnitDeployed, [Values] bool isOtherUnitAlive)
    {
        await AddLaneAsync(_playerId, isCompleted: false);
        int commandId = await AddCommandAsync();
        int unitId = await AddUnitAsync(_playerId, isDeployed ? BattleTileId(4, 9) : null, commandId: commandId);
        await AddUnitAsync(_playerId, isOtherUnitDeployed ? BattleTileId(5, 9) : null, commandId: commandId, healthy: isOtherUnitAlive ? 50 : 0);

        PlayerBattleMapView view = await ReadAsync();
        string forceName = isDeployed ? view.Units.Single(unit => unit.UnitInstanceId == unitId).ForceName : view.UndeployedUnits.Single(unit => unit.UnitInstanceId == unitId).ForceName;

        Assert.That(forceName, Is.EqualTo(isOtherUnitAlive ? "Command" : "Settler"));
    }

    [Test, Description("An enemy is sent under the Force that sees it and no other, so the client cannot show it while another is selected.")]
    public async Task ShouldShowAnEnemyOnlyToTheObserverThatSeesItAsync()
    {
        int seeingCommandId = await CommandIdOfAsync(await AddUnitAsync(_playerId, x: 4, y: 9));
        int farCommandId = await CommandIdOfAsync(await AddUnitAsync(_playerId, x: 14, y: 3));
        int enemyId = await AddUnitAsync(_enemyPlayerId, x: 6, y: 9, healthy: 40, injured: 10);

        PlayerBattleMapView view = await ReadAsync();
        IBattleMapUnit enemy = view.Observers.Single(observer => observer.Id == seeingCommandId).Enemies.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.Observers.Single(observer => observer.Id == farCommandId).Enemies, Is.Empty);
            Assert.That(enemy, Is.EqualTo(new BattleMapUnit
            {
                Id = await BattleUnitIdAsync(enemyId),
                X = 6,
                Y = 9,
                OwnerPlayerId = _enemyPlayerId,
                UnitTemplateId = _settlerTemplateId,
                HealthyTroops = 40,
                InjuredTroops = 10,
                InitialStrength = 50
            }));
        }
    }

    [Test, Description("The Player is told the mode of each of their own Units, and nothing in the response gives away that an enemy in sight has one.")]
    public async Task ShouldSendTheMovementModeOfOwnUnitsOnlyAsync()
    {
        Dictionary<int, MovementMode> modesByUnitId = [];

        foreach (MovementMode mode in Enum.GetValues<MovementMode>())
        {
            modesByUnitId.Add(await AddUnitAsync(_playerId, x: 4 + (int)mode, y: 9), mode);
        }

        int enemyId = await AddUnitAsync(_enemyPlayerId, x: 5, y: 10);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            foreach (BattleUnit piece in await context.BattleUnits.ToListAsync())
            {
                piece.MovementMode = modesByUnitId.GetValueOrDefault(piece.UnitInstanceId, MovementMode.Stealth);
            }

            await context.SaveChangesAsync();
        }

        PlayerBattleMapView view = await ReadAsync();
        int enemyBattleUnitId = await BattleUnitIdAsync(enemyId);
        string[] enemiesJson = [.. view.Observers.SelectMany(observer => observer.Enemies).Select(enemy => JsonSerializer.Serialize(enemy, enemy.GetType()))];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.Units.ToDictionary(unit => unit.UnitInstanceId, unit => unit.MovementMode), Is.EquivalentTo(modesByUnitId));
            Assert.That(enemiesJson, Is.Not.Empty.And.All.Contains($"\"Id\":{enemyBattleUnitId},"));
            Assert.That(enemiesJson, Has.None.Contains(nameof(MovementMode)));
        }
    }

    [Test, Description("An enemy out of everyone's sight is nowhere in the response, not even as an id.")]
    public async Task ShouldNotSendAnEnemyNobodySeesAsync()
    {
        int ownUnitId = await AddUnitAsync(_playerId, x: 4, y: 9);
        int enemyId = await AddUnitAsync(_enemyPlayerId, x: 15, y: 9);

        string json = JsonSerializer.Serialize<IPlayerBattleMapView>(await ReadAsync());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(json, Does.Contain($"\"Id\":{await BattleUnitIdAsync(ownUnitId)},"), "The search has to be able to find a Unit that is sent.");
            Assert.That(json, Does.Not.Contain($"\"Id\":{await BattleUnitIdAsync(enemyId)},"));
        }
    }

    [Test, Description("An enemy in range but behind a tree is not sent.")]
    public async Task ShouldNotSendAnEnemyBehindATreeAsync()
    {
        await AddUnitAsync(_playerId, x: 4, y: 9);
        await AddUnitAsync(_enemyPlayerId, x: 6, y: 9);

        bool[] trees = new bool[_SIZE * _SIZE];
        trees[(9 * _SIZE) + 5] = true;

        PlayerBattleMapView view = await ReadAsync(TreeReaderReturning(ServiceResult<IReadOnlyList<bool>>.Succeed(trees)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.Observers.Single().Enemies, Is.Empty);
            Assert.That(view.Tiles.Single(tile => tile is { X: 5, Y: 9 }).HasTree, Is.True, "The tree itself is seen.");
        }
    }

    [Test, Description("From below a cliff the ground on top is explored, but an enemy standing on it is not sent.")]
    public async Task ShouldExploreACliffTopWithoutShowingTheEnemyOnItAsync()
    {
        await AddUnitAsync(_playerId, x: 4, y: 9);
        await AddUnitAsync(_enemyPlayerId, x: 5, y: 9);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            int cliffTileId = BattleTileId(5, 9);
            await context.BattleMap.Where(tile => tile.Id == cliffTileId).ExecuteUpdateAsync(set => set.SetProperty(tile => tile.AltitudeLevel, 3));
        }

        PlayerBattleMapView view = await ReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.Tiles.Single(tile => tile is { X: 5, Y: 9 }).AltitudeLevel, Is.EqualTo(3));
            Assert.That(WatchedBy(view.Observers.Single()), Does.Not.Contain((5, 9)));
            Assert.That(view.Observers.Single().Enemies, Is.Empty);
            Assert.That(view.GroupSteps.Single().Steps.Single(step => step is { X: 5, Y: 9 }).Refusals, Does.Not.Contain(BattleGroupStepRules.OCCUPIED_MESSAGE));
            Assert.That(
                view.GroupSteps.Single().Steps.Single(step => step is { X: 5, Y: 9 }).EntryRefusals.Select(refusal => refusal.Reason),
                Does.Not.Contain(BattleGroupStepRules.OCCUPIED_MESSAGE));
        }
    }

    [Test, Description("The tiles around a Force say what a step costs, and tell one it cannot enter from one it only lacks the movement for.")]
    public async Task ShouldJudgeTheTilesAroundAForceAsync()
    {
        int unitId = await AddUnitAsync(_playerId, x: 2, y: 9);
        await AddUnitAsync(_enemyPlayerId, x: 3, y: 9);
        await SetBattleMovementAsync(unitId, remainingRaw: 1_500, allowanceRaw: 6_000);
        await SetGroundAsync(x: 2, y: 8, BattleMapBiomeType.Coastal);
        await SetGroundAsync(x: 2, y: 10, BattleMapBiomeType.DeepSnow);

        PlayerBattleMapView view = await ReadAsync();
        IBattleMapGroupSteps group = view.GroupSteps.Single();
        IBattleMapStep StepTo(int x, int y) => group.Steps.Single(step => step.X == x && step.Y == y);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.Units.Select(unit => (unit.BattleMovementRemaining, unit.BattleMovementPoints)), Is.EqualTo(new[] { (1.5m, 6m) }));
            Assert.That(group.BattleUnitIds, Is.EqualTo(new[] { await BattleUnitIdAsync(unitId) }), "An enemy's steps are never sent.");
            Assert.That(group.Steps, Has.Count.EqualTo(8));

            Assert.That(StepTo(3, 10), Has.Property(nameof(IBattleMapStep.Cost)).EqualTo(1m).And.Property(nameof(IBattleMapStep.IsBlocked)).False.And.Property(nameof(IBattleMapStep.Refusals)).Empty);

            Assert.That(StepTo(2, 10).IsBlocked, Is.False);
            Assert.That(StepTo(2, 10).Cost, Is.Null);
            Assert.That(StepTo(2, 10).Refusals, Is.EqualTo(new[] { BattleGroupStepRules.INSUFFICIENT_MOVEMENT_MESSAGE }));

            Assert.That(StepTo(2, 8).IsBlocked, Is.True);
            Assert.That(StepTo(2, 8).Refusals.Single(), Does.EndWith(": Cannot enter the sea."));
            Assert.That(StepTo(3, 9).IsBlocked, Is.True);
            Assert.That(StepTo(3, 9).Refusals, Is.EqualTo(new[] { BattleGroupStepRules.OCCUPIED_MESSAGE }));
            Assert.That(StepTo(1, 9).IsBlocked, Is.True);
            Assert.That(StepTo(1, 9).Refusals, Is.EqualTo(new[] { BattleGroupStepRules.OUTSIDE_BATTLEFIELD_MESSAGE }));

            Assert.That(group.Steps.Where(step => step.IsClosedByTerrain).Select(step => (step.X, step.Y)), Is.EqualTo(new[] { (2, 8) }), "Only the sea is closed by its terrain.");
        }
    }

    [Test, Description("A group's cost is the most any of its Units would pay, since they all have to take the step together.")]
    public async Task ShouldSendTheHighestCostInAGroupAsync()
    {
        int commandId = await AddCommandAsync();
        int cheaperUnitId = await AddUnitAsync(_playerId, x: 4, y: 9, commandId);
        int dearerUnitId = await AddUnitAsync(_playerId, x: 4, y: 9, commandId);

        // The first still has its full allowance, so it may pay all of it for ground that costs more.
        await SetBattleMovementAsync(cheaperUnitId, remainingRaw: 1_000, allowanceRaw: 1_000);
        await SetBattleMovementAsync(dearerUnitId, remainingRaw: 3_000, allowanceRaw: 1_000);
        await SetGroundAsync(x: 5, y: 9, BattleMapBiomeType.DeepSnow);

        PlayerBattleMapView view = await ReadAsync();

        Assert.That(view.GroupSteps.Single().Steps.Single(step => step is { X: 5, Y: 9 }).Cost, Is.EqualTo(2m));
    }

    [Test, Description("A closed tile says which Units it is closed to, so that a split can send the others there.")]
    public async Task ShouldSayWhichUnitsCannotEnterATileAsync()
    {
        int commandId = await AddCommandAsync();
        int footUnitId = await AddUnitAsync(_playerId, x: 4, y: 9, commandId);
        int mountedUnitId = await AddUnitAsync(_playerId, x: 4, y: 9, commandId);
        await SetBattleMovementAsync(footUnitId, remainingRaw: 6_000, allowanceRaw: 6_000);
        await SetBattleMovementAsync(mountedUnitId, remainingRaw: 6_000, allowanceRaw: 6_000);
        await MountUnitAsync(mountedUnitId);
        await SetGroundAsync(x: 5, y: 9, BattleMapBiomeType.Bog);

        PlayerBattleMapView view = await ReadAsync();
        IBattleMapStep bog = view.GroupSteps.Single().Steps.Single(step => step is { X: 5, Y: 9 });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bog.IsBlocked, Is.True);
            Assert.That(bog.EntryRefusals.Select(refusal => refusal.BattleUnitId), Is.EqualTo(new[] { await BattleUnitIdAsync(mountedUnitId) }));
            Assert.That(bog.EntryRefusals.Single().Reason, Does.EndWith(": Cannot enter bog."));
        }
    }

    [Test, Description("A tile can be open to a step but closed to a split, because the split costs 1 more.")]
    public async Task ShouldCloseATileToASplitTheUnitCannotAffordAsync()
    {
        int unitId = await AddUnitAsync(_playerId, x: 4, y: 9);
        await SetBattleMovementAsync(unitId, remainingRaw: 1_500, allowanceRaw: 6_000);

        PlayerBattleMapView view = await ReadAsync();
        IBattleMapStep step = view.GroupSteps.Single().Steps.Single(step => step is { X: 5, Y: 9 });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(step.Refusals, Is.Empty);
            Assert.That(step.EntryRefusals.Single().Reason, Does.EndWith("Need: 2, Have: 1.5"));
        }
    }

    [Test, Description("A tile another Force stands on, or outside the red border, is closed to every Unit of the group.")]
    public async Task ShouldCloseAnOccupiedTileToTheWholeGroupAsync()
    {
        int commandId = await AddCommandAsync();
        int[] unitIds = [await AddUnitAsync(_playerId, x: 2, y: 9, commandId), await AddUnitAsync(_playerId, x: 2, y: 9, commandId)];
        int[] battleUnitIds = [await BattleUnitIdAsync(unitIds[0]), await BattleUnitIdAsync(unitIds[1])];
        await AddUnitAsync(_enemyPlayerId, x: 3, y: 9);

        PlayerBattleMapView view = await ReadAsync();
        IReadOnlyCollection<IBattleMapStep> steps = view.GroupSteps.Single().Steps;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                steps.Single(step => step is { X: 3, Y: 9 }).EntryRefusals.Select(refusal => (refusal.BattleUnitId, refusal.Reason)),
                Is.EqualTo(battleUnitIds.Select(id => (id, BattleGroupStepRules.OCCUPIED_MESSAGE))));
            Assert.That(
                steps.Single(step => step is { X: 1, Y: 9 }).EntryRefusals.Select(refusal => (refusal.BattleUnitId, refusal.Reason)),
                Is.EqualTo(battleUnitIds.Select(id => (id, BattleGroupStepRules.OUTSIDE_BATTLEFIELD_MESSAGE))));
        }
    }

    [TestCase(TurnQueueParticipantStatus.TakingTurn, true, Description = "In its own battle turn a Command with movement left can be split.")]
    [TestCase(TurnQueueParticipantStatus.Pending, false, Description = "Outside its own battle turn a Command can see Split, but not use it.")]
    public async Task ShouldOfferSplitToADeployedCommandAsync(TurnQueueParticipantStatus status, bool isEnabled)
    {
        int commandId = await AddCommandAsync();
        int firstUnitId = await AddUnitAsync(_playerId, x: 4, y: 9, commandId);
        int secondUnitId = await AddUnitAsync(_playerId, x: 4, y: 9, commandId);
        await SetBattleMovementAsync(firstUnitId, remainingRaw: 2_000, allowanceRaw: 6_000);
        await SetBattleMovementAsync(secondUnitId, remainingRaw: 2_000, allowanceRaw: 6_000);
        await AddLaneAsync(_playerId, isCompleted: false, status);

        PlayerBattleMapView view = await ReadAsync();
        IBattleMapAction action = view.GroupSteps.Single().Actions.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((action.ActionType, action.Label, action.DisplayOrder), Is.EqualTo((BattleActionType.SplitForce, "Split Force", 1000)));
            Assert.That(action.IsEnabled, Is.EqualTo(isEnabled));
            Assert.That(action.DisabledReasons, Is.EqualTo(isEnabled ? Array.Empty<string>() : [BattleSplitRules.NOT_YOUR_TURN_MESSAGE]));
        }
    }

    [Test, Description("A lone Unit is offered Split only when it has formations to cut, which an unled one never has.")]
    public async Task ShouldOfferSplitToALoneUnitOnlyWithFormationsAsync([Values] LeadershipModel leadershipModel)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await context.Tags
                .Where(tag => context.CompiledUnitTemplates.Any(compiled => compiled.UnitTemplateId == _settlerTemplateId && compiled.OrganisationTagId == tag.Id))
                .ExecuteUpdateAsync(set => set.SetProperty(tag => tag.LeadershipModel, leadershipModel));
        }

        await AddUnitAsync(_playerId, x: 4, y: 9);

        PlayerBattleMapView view = await ReadAsync();

        Assert.That(view.GroupSteps.Single().Actions.Select(action => action.ActionType), Is.EqualTo(leadershipModel == LeadershipModel.Commissioned ? new[] { BattleActionType.SplitForce } : []));
    }

    [Test, Description("A battle map has no spotting roll: an enemy in sight is shown even if the Player never spotted it on the campaign map.")]
    public async Task ShouldShowAnEnemyNeverSpottedOnTheCampaignMapAsync()
    {
        await AddUnitAsync(_playerId, x: 4, y: 9);
        int enemyId = await AddUnitAsync(_enemyPlayerId, x: 6, y: 9);
        int enemyCommandId = await CommandIdOfAsync(enemyId);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            Assert.That(await context.PlayerSpottedForces.AnyAsync(spotting => spotting.CommandId == enemyCommandId), Is.False);
        }

        PlayerBattleMapView view = await ReadAsync();

        Assert.That(view.Observers.Single().Enemies.Select(enemy => enemy.Id), Is.EqualTo(new[] { await BattleUnitIdAsync(enemyId) }));
    }

    [Test, Description("The Player always knows where their own Units are, and which Command each is in.")]
    public async Task ShouldAlwaysSendThePlayersOwnUnitsAsync()
    {
        int commandId = await AddCommandAsync();
        int loneUnitId = await AddUnitAsync(_playerId, x: 4, y: 9);
        int commandedUnitId = await AddUnitAsync(_playerId, x: 14, y: 3, commandId);

        PlayerBattleMapView view = await ReadAsync();

        Assert.That(view.Units.Select(unit => (unit.UnitInstanceId, unit.X, unit.Y, unit.OwnerPlayerId, unit.CommandId)), Is.EquivalentTo(new[]
        {
            (loneUnitId, 4, 9, _playerId, (int?)await CommandIdOfAsync(loneUnitId)),
            (commandedUnitId, 14, 3, _playerId, (int?)commandId)
        }));
    }

    [Test, Description("Units waiting to be deployed are sent with their area but are not on the map and see nothing, and an enemy's are never sent.")]
    public async Task ShouldSendOnlyThePlayersOwnUndeployedUnitsAsync()
    {
        await AddLaneAsync(_playerId, isCompleted: false);
        int undeployedId = await AddUnitAsync(_playerId, battleTileId: null);
        int deployedId = await AddUnitAsync(_playerId, x: 4, y: 9);
        await AddUnitAsync(_enemyPlayerId, battleTileId: null);

        PlayerBattleMapView view = await ReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.UndeployedUnits.Select(unit => (unit.UnitInstanceId, unit.DeploymentArea, unit.HealthyTroops)), Is.EqualTo(new[] { (undeployedId, BattleDeploymentArea.West, 50) }));
            Assert.That(view.Units.Select(unit => unit.UnitInstanceId), Is.EqualTo(new[] { deployedId }));
            Assert.That(ExploredTiles(view), Is.EquivalentTo(SquareAround(4, 9)));
        }
    }

    [Test, Description("A Unit with no troops left is not on the field: it is not shown, and it sees nothing.")]
    public async Task ShouldLeaveOutWipedOutUnitsAsync()
    {
        int unitId = await AddUnitAsync(_playerId, x: 4, y: 9);
        await AddUnitAsync(_playerId, x: 14, y: 3, healthy: 0);
        await AddUnitAsync(_enemyPlayerId, x: 6, y: 9, healthy: 0);

        PlayerBattleMapView view = await ReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.Units.Select(unit => unit.UnitInstanceId), Is.EqualTo(new[] { unitId }));
            Assert.That(view.Observers.Single().Enemies, Is.Empty);
            Assert.That(ExploredTiles(view), Is.EquivalentTo(SquareAround(4, 9)));
        }
    }

    [Test, Description("A Unit whose battle tile belongs to another map is logged and left out, rather than failing the read for everybody else.")]
    public async Task ShouldLogAUnitThatIsNotOnTheMapAsync()
    {
        int unitId = await AddUnitAsync(_playerId, x: 4, y: 9);
        int strayUnitId;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddBattleMapAsync(context, _otherTileId, _OTHER_FIRST_BATTLE_TILE_ID, _SIZE);
            strayUnitId = await AddUnitAsync(_playerId, battleTileId: _OTHER_FIRST_BATTLE_TILE_ID);
        }

        PlayerBattleMapView view = await ReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.Observers.Select(observer => observer.Id), Is.EqualTo(new[] { await CommandIdOfAsync(unitId) }));
            Assert.That(view.Units.Select(unit => unit.UnitInstanceId), Is.EqualTo(new[] { unitId }));
            Assert.That(_logger.Entries, Has.Some.Matches<CapturedLogEntry>(entry => entry.Level == LogLevel.Warning && entry.Message.Contains(strayUnitId.ToString())));
        }
    }

    [TestCase(true, false, true, Description = "A Player fighting here is told which Battle it is, because the battle turn routes need its id.")]
    [TestCase(false, false, false, Description = "A Player with an old view of this ground is not told that others are fighting on it now.")]
    [TestCase(true, true, false, Description = "A finished Battle has no Turns left to take, so its id is not sent.")]
    public async Task ShouldNameOnlyAnOpenBattleThePlayerIsFightingAsync(bool isFighting, bool isCompleted, bool isNamed)
    {
        await AddLaneAsync(isFighting ? _playerId : _enemyPlayerId, isCompleted);

        PlayerBattleMapView view = await ReadAsync();

        Assert.That(view.BattleId, Is.EqualTo(isNamed ? _battleId : null));
    }

    [Test, Description("After the battle the map still opens with what was explored, and nothing watched.")]
    public async Task ShouldStillOpenAfterTheBattleAsync()
    {
        int[] exploredIds = [.. Enumerable.Range(0, 5).Select(x => BattleTileId(x, 0))];

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            ServiceResult<int> explored = await BuildPlayerBattleMapService().ExploreAsync(context, _battleMapIndexId, _playerId, exploredIds, _playerTurnId);

            Assert.That(explored.SuccessValue, Is.EqualTo(exploredIds.Length));
        }

        PlayerBattleMapView view = await ReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ExploredTiles(view), Is.EquivalentTo(Enumerable.Range(0, 5).Select(x => (x, 0))));
            Assert.That(view.Observers, Is.Empty);
            Assert.That(view.Units, Is.Empty);
        }
    }

    [TestCase(2, 2, Description = "A battle map the Player has no view of is refused, without reading it.")]
    [TestCase(1, 1, Description = "A tile with no battle map is refused in the same words, so asking never reveals where others have fought.")]
    public async Task ShouldGiveTheSameAnswerWithNoMapAsWithoutAViewAsync(int x, int y)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await context.PlayerBattleMaps.Where(row => row.PlayerId == _playerId).ExecuteDeleteAsync();
        }

        IBattleMapTreeReader treeReader = TreeReaderReturning(ServiceResult<IReadOnlyList<bool>>.Fail("The trees cannot be read."));

        ServiceResult<PlayerBattleMapView> result = await BuildHandler(treeReader).Handle(new GetPlayerBattleMapRequest(_gameId, _playerId, x, y), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
            Assert.That(result.Errors, Is.EqualTo(new[] { BattleMapTerrain.NOT_FOUND_MESSAGE }));
        }

        await treeReader.DidNotReceive().GetTreesAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyList<BiomeType>>(), Arg.Any<IReadOnlyList<BattleMapBiomeType>>(), Arg.Any<CancellationToken>());
    }

    [Test, Description("One Unit can see the whole of the largest map at once, which is more tiles than SQL Server takes as parameters.")]
    public async Task ShouldExploreAWholeLargeMapAtOnceAsync()
    {
        const int size = TestGameSettings.MAXIMUM_BATTLE_MAP_SIZE;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await context.GameIndex.Where(game => game.Id == _gameId).ExecuteUpdateAsync(set => set.SetProperty(game => game.BattleMapSize, size));
            await SetSightAsync(context, 60_000);
            await AddBattleMapAsync(context, _otherTileId, _OTHER_FIRST_BATTLE_TILE_ID, size);
        }

        await AddUnitAsync(_playerId, battleTileId: _OTHER_FIRST_BATTLE_TILE_ID, campaignTileId: _otherTileId);

        PlayerBattleMapView view = await ReadAsync(x: 3, y: 3);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ExploredTiles(view).Count(), Is.EqualTo(size * size));
            Assert.That(await verify.PlayerBattleMaps.CountAsync(row => row.PlayerId == _playerId && row.LastSeenOnTurnId == _playerTurnId), Is.EqualTo(size * size));
        }
    }

    private static int BattleTileId(int x, int y) => _FIRST_BATTLE_TILE_ID + (y * _SIZE) + x;

    private static IEnumerable<(int X, int Y)> SquareAround(int centreX, int centreY)
    {
        return Enumerable.Range(0, _SQUARE_SEEN).Select(index => (centreX - _RANGE + (index % ((2 * _RANGE) + 1)), centreY - _RANGE + (index / ((2 * _RANGE) + 1))));
    }

    private static IEnumerable<(int X, int Y)> ExploredTiles(PlayerBattleMapView view)
    {
        return view.Tiles.Where(tile => tile.BiomeTypeId != null).Select(tile => (tile.X, tile.Y));
    }

    private static IEnumerable<(int X, int Y)> WatchedBy(IBattleMapObserver observer)
    {
        return observer.WatchedTiles.Select(tile => (tile.X, tile.Y));
    }

    private static PlayerBattleMapService BuildPlayerBattleMapService() => new(NullLogger<PlayerBattleMapService>.Instance);

    private static IBattleMapTreeReader TreeReaderReturning(ServiceResult<IReadOnlyList<bool>> result)
    {
        IBattleMapTreeReader treeReader = Substitute.For<IBattleMapTreeReader>();
        treeReader.GetTreesAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyList<BiomeType>>(), Arg.Any<IReadOnlyList<BattleMapBiomeType>>(), Arg.Any<CancellationToken>()).Returns(result);

        return treeReader;
    }

    private GetPlayerBattleMapHandler BuildHandler(IBattleMapTreeReader? treeReader = null)
    {
        return new GetPlayerBattleMapHandler(
            _logger,
            DbFactory,
            new BattleMapTerrainReader(
                NullLogger<BattleMapTerrainReader>.Instance,
                treeReader ?? new BattleMapTreeReader(NullLogger<BattleMapTreeReader>.Instance, new MapResourceRegenerationReader())),
            BuildPlayerBattleMapService(),
            new CampaignTurnService(NullLogger<CampaignTurnService>.Instance, DbFactory),
            TestGameSettings.Create(),
            TestOrganisations.CreateMediator());
    }

    private async Task<PlayerBattleMapView> ReadAsync(IBattleMapTreeReader? treeReader = null, int x = 2, int y = 2)
    {
        ServiceResult<PlayerBattleMapView> result = await BuildHandler(treeReader).Handle(new GetPlayerBattleMapRequest(_gameId, _playerId, x, y), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    private async Task<int> TileIdAsync(AscendantEmpireContext context, int x, int y)
    {
        return await context.CampaignMaps.Where(tile => tile.GameId == _gameId && tile.XCoord == x && tile.YCoord == y).Select(tile => tile.CampaignMapId).SingleAsync();
    }

    private async Task SetSightAsync(AscendantEmpireContext context, long sightRaw)
    {
        await context.CompiledUnitTemplates.Where(compiled => compiled.UnitTemplateId == _settlerTemplateId).ExecuteUpdateAsync(set => set.SetProperty(compiled => compiled.TotalSight, sightRaw));
    }

    private async Task SetBattleMovementAsync(int unitId, long remainingRaw, long allowanceRaw)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        await context.BattleUnits.Where(unit => unit.UnitInstanceId == unitId).ExecuteUpdateAsync(set => set.SetProperty(unit => unit.BattleMovementRemaining, remainingRaw));
        await context.CompiledUnitTemplates.Where(compiled => compiled.UnitTemplateId == _settlerTemplateId).ExecuteUpdateAsync(set => set.SetProperty(compiled => compiled.BattlefieldMovementPoints, allowanceRaw));
    }

    /// <summary>Gives the Unit a template of its own, which moves as a mounted one does.</summary>
    private async Task MountUnitAsync(int unitId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int bodyId = await context.UnitTemplates.Where(template => template.Id == _settlerTemplateId).Select(template => template.BodyComponentId).SingleAsync();
        UnitInstance unit = await context.UnitInstances.SingleAsync(unit => unit.Id == unitId);

        unit.UnitTemplate = new UnitTemplate
        {
            DisplayName = "Horseman",
            MapImagePath = "unit.png",
            BodyComponentId = bodyId,
            Compiled = new CompiledUnitTemplate
            {
                DisplayName = "Horseman",
                MapImagePath = "unit.png",
                BodyComponentId = bodyId,
                MovementDomain = DomainType.Land,
                MovementClass = MovementClass.Mounted,
                BattlefieldMovementPoints = 6_000,
                TotalSight = _SIGHT_OF_ONE
            }
        };

        await context.SaveChangesAsync();
    }

    private async Task SetGroundAsync(int x, int y, BattleMapBiomeType ground)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        int tileId = BattleTileId(x, y);
        await context.BattleMap.Where(tile => tile.Id == tileId).ExecuteUpdateAsync(set => set.SetProperty(tile => tile.BattleMapBiomeTypeId, ground));
    }

    /// <summary>Writes a level, treeless battle map, and gives both Players an unexplored view of it.</summary>
    private async Task<int> AddBattleMapAsync(AscendantEmpireContext context, int campaignTileId, int firstBattleTileId, int size)
    {
        BattleMapIndex index = new() { CampaignMapId = campaignTileId, BattleMapOffsetId = firstBattleTileId, GenerationStatus = MapCreationStatus.Complete };
        context.BattleMapIndex.Add(index);
        await context.SaveChangesAsync();

        context.BattleMap.AddRange(BattleMapTestData.NewBattleTiles(index.Id, firstBattleTileId, size, biome: BiomeType.Desert));
        await context.SaveChangesAsync();

        ServiceResult<int> initialised = await BuildPlayerBattleMapService().InitialiseAsync(context, _gameId, index.Id, [_playerId, _enemyPlayerId]);

        Assert.That(initialised.HasSucceeded, Is.True, () => string.Join("; ", initialised.Errors));

        return index.Id;
    }

    private Task<int> AddUnitAsync(int playerId, int x, int y, int? commandId = null, int healthy = 50, int injured = 0)
    {
        return AddUnitAsync(playerId, BattleTileId(x, y), commandId: commandId, healthy: healthy, injured: injured);
    }

    /// <summary>Adds a Unit fighting whole in the Battle, waiting to be deployed when it has no tile, and returns the Unit's own id.</summary>
    private async Task<int> AddUnitAsync(int playerId, int? battleTileId, int? campaignTileId = null, int? commandId = null, int healthy = 50, int injured = 0)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance unit = new()
        {
            GameId = _gameId,
            PlayerId = playerId,
            PopulationAssetId = _civiliansAssetId,
            NationalityPlayerId = playerId,
            CampaignMapTileId = campaignTileId ?? _tileId,
            BattleId = _battleId,
            DeploymentArea = BattleDeploymentArea.West,
            UnitTemplateId = _settlerTemplateId,
            InitialStrength = 50,
            HealthyCount = healthy,
            InjuredCount = injured,
            CampaignMovementRemaining = 0
        };

        context.BattleUnits.Add(new BattleUnit { BattleId = _battleId, UnitInstance = TestUnits.WithCommand(unit, commandId), BattleMapTileId = battleTileId, Size = 50, HealthyCount = healthy, InjuredCount = injured });
        await context.SaveChangesAsync();

        return unit.Id;
    }

    private async Task<int> CommandIdOfAsync(int unitId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.UnitInstances.Where(unit => unit.Id == unitId).Select(unit => unit.CommandId).SingleAsync();
    }

    private async Task<int> BattleUnitIdAsync(int unitId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.BattleUnits.Where(unit => unit.UnitInstanceId == unitId).Select(unit => unit.Id).SingleAsync();
    }

    /// <summary>Gives the Battle its lane, with one Player in it.</summary>
    private async Task AddLaneAsync(int fightingPlayerId, bool isCompleted, TurnQueueParticipantStatus status = TurnQueueParticipantStatus.Pending)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TurnQueues.Add(new TurnQueue
        {
            GameId = _gameId,
            QueueType = TurnQueueType.Battle,
            BattleId = _battleId,
            CurrentRoundNumber = 1,
            IsCompleted = isCompleted,
            RowVersion = [],
            TurnQueueParticipants = [new TurnQueueParticipant { PlayerId = fightingPlayerId, TurnOrder = 1, IsActiveInLane = true, Status = status, RowVersion = [] }]
        });

        await context.SaveChangesAsync();
    }

    private async Task SetBattleGroupNumberAsync(int unitId, int number)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        await context.BattleUnits.Where(unit => unit.UnitInstanceId == unitId).ExecuteUpdateAsync(set => set.SetProperty(unit => unit.BattleGroupNumber, (int?)number));
    }

    private async Task<int> AddCommandAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Command command = new() { GameId = _gameId, OwnerPlayerId = _playerId, CampaignMapTileId = _tileId };
        context.Commands.Add(command);
        await context.SaveChangesAsync();

        return command.Id;
    }

    /// <summary>Ends the open Turn and opens the same Player's next one, a Round later.</summary>
    private async Task<int> OpenNextTurnAsync(AscendantEmpireContext context)
    {
        var current = await context.PlayerTurns.Where(turn => turn.Id == _playerTurnId).Select(turn => new { turn.TurnQueueId, turn.RoundNumber }).SingleAsync();
        await context.PlayerTurns.Where(turn => turn.Id == _playerTurnId).ExecuteUpdateAsync(set => set.SetProperty(turn => turn.EndedAt, (DateTimeOffset?)DateTimeOffset.UtcNow));

        ServiceResult<int> opened = await new PlayerTurnService(NullLogger<PlayerTurnService>.Instance, DbFactory)
            .OpenPlayerTurnAsync(context, current.TurnQueueId, _playerId, current.RoundNumber + 1);

        Assert.That(opened.HasSucceeded, Is.True, () => string.Join("; ", opened.Errors));

        return opened.SuccessValue;
    }
}
