using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.BattleMaps;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Players.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Tests.Features.Turns.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Battles.Services;

/// <summary>
/// Tests for <see cref="BattleEngagementService"/>, which starts a Battle when a Force steps onto another Player's Forces.
/// </summary>
/// <remarks>
/// <para>
/// On the containerised tier, for the reasons <c>testing.md</c> names: the battle map is bulk-copied inside its own transaction, commencing saves twice inside another, sequences are allocated
/// with raw SQL, and the point of the whole service is that the step and the Battle commit together or not at all - which only a real database can show.
/// </para>
/// <para>
/// Each test stages the attacker's step the way <c>StepForceHandler</c> does - through the real <see cref="ForceLifecycleWriter"/>, with the movement paid - and then hands the same context to
/// the service, so what is proven is the handler's real save path rather than a stand-in for it. The handler's decision to start a Battle at all is covered in-memory by
/// <c>StepForceHandlerTests</c>.
/// </para>
/// <para>
/// The attacker stands at (1, 2) and steps East onto the defender at (2, 2), on a 30 x 30 battle map, so the attacker deploys on the west edge and the defender on the east.
/// </para>
/// <para>
/// The game has a third Player who takes no part, so that it can be shown a bystander gets no view of the battle map.
/// </para>
/// </remarks>
[TestFixture]
internal class BattleEngagementServicePersistenceTests : GameSqlServerTestBase
{
    private const int _MAP_WIDTH = 4;
    private const int _MAP_HEIGHT = 4;

    /// <summary>An attacker, a defender and a bystander.</summary>
    private const int _NUMBER_OF_PLAYERS = 3;

    /// <summary>The smallest the request validator allows, so each generated map is 900 tiles rather than 2,500.</summary>
    private const int _BATTLE_MAP_SIZE = 30;

    /// <summary>The seeded settler tag is unled with a base size of 25, so a Force must be a multiple of it.</summary>
    private const int _SETTLER_SIZE = 50;

    /// <summary>What the attacker holds before the step, and what the step costs: flat grassland at 1.0 point.</summary>
    private const long _STARTING_MOVEMENT = 2_000;
    private const long _ENTRY_COST = 1_000;

    /// <summary>A Player Turn id no row has, for provoking the foreign key on a history row.</summary>
    private const int _MISSING_PLAYER_TURN_ID = 999_999;

    private int _gameId;
    private int _attackingPlayerId;
    private int _defendingPlayerId;
    private int _bystandingPlayerId;
    private int _playerTurnId;
    private int _roundNumber;
    private int _originTileId;
    private int _targetTileId;
    private int _attackerId;
    private int _defenderId;
    private int _attackerCommandId;
    private int _defenderCommandId;

    private IMediator _mediator = null!;

    /// <summary>Captures what the service logs, so a failed commence can report the exception behind it.</summary>
    /// <remarks>Replaced in every set-up, so an exception logged by one test is never reported against the next.</remarks>
    private CapturingLogger<BattleEngagementService> _engagementLogger = null!;

    [SetUp]
    public async Task SetUpGameAsync()
    {
        _engagementLogger = new CapturingLogger<BattleEngagementService>();

        await SeedGameAsync(mapWidth: _MAP_WIDTH, mapHeight: _MAP_HEIGHT, numberOfPlayers: _NUMBER_OF_PLAYERS);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            CampaignMapGalleryIndex galleryIndex = await seed.CampaignMapGalleryIndex.SingleAsync(cmi => cmi.Id == _galleryIndexId);
            galleryIndex.PropertiesJson = """{"seed":"123456789"}""";

            // The shared fixture seeds only the Unknown and Grassland biomes, but the generator gives rivers and shores a water biome. Its bulk copy skips constraint
            // checks, so those tiles are written regardless; copying their biomes into a player's view is a checked update, and would break the foreign key without the catalogue rows a real
            // database seeds for every BiomeType.
            HashSet<BiomeType> seededBiomes = [.. await seed.CampaignBiomes.Select(b => b.BiomeTypeId).ToListAsync()];

            foreach (BiomeType biomeType in Enum.GetValues<BiomeType>().Where(biomeType => seededBiomes.Contains(biomeType) == false))
            {
                seed.CampaignBiomes.Add(new CampaignBiome
                {
                    BiomeTypeId = biomeType,
                    Name = biomeType.ToString(),
                    MapEditorHtmlColor = "#808080",
                    MovementCost = 1.0m,
                    DoesBlockSight = false,
                    IsWater = false,
                    IsTraversable = true,
                    RegenerationPercent = 0.1m,
                    IsPaintableOnCampaignMap = false,
                    CanBeElevated = true
                });
            }

            await seed.SaveChangesAsync();
        }

        ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Engagement Game", NumberOfPlayers: _NUMBER_OF_PLAYERS, BattleMapSize: _BATTLE_MAP_SIZE, GenerationSeed: 42),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        _gameId = setupResult.SuccessValue;

        // Opens the first Player's Turn, so they are the attacker.
        _playerTurnId = await OpenFirstPlayerTurnAsync(_gameId);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            int[] playerIds = await context.Players.Where(p => p.GameId == _gameId).OrderBy(p => p.Id).Select(p => p.Id).ToArrayAsync();

            _attackingPlayerId = playerIds[0];
            _defendingPlayerId = playerIds[1];
            _bystandingPlayerId = playerIds[2];

            _roundNumber = await context.TurnQueues
                .Where(q => q.GameId == _gameId && q.QueueType == TurnQueueType.Campaign && q.BattleId == null)
                .Select(q => q.CurrentRoundNumber)
                .SingleAsync();

            _originTileId = await TileIdAsync(context, x: 1, y: 2);
            _targetTileId = await TileIdAsync(context, x: 2, y: 2);

            int settlerTemplateId = await context.UnitTemplates.Where(t => t.Code == "SETTLER").Select(t => t.Id).SingleAsync();

            // Placed directly rather than spawned, away from the starting armies on row 0, so the only Forces on either tile are these two.
            var attacker = NewSettler(_attackingPlayerId, _originTileId, settlerTemplateId);
            var defender = NewSettler(_defendingPlayerId, _targetTileId, settlerTemplateId);

            context.UnitInstances.AddRange(attacker, defender);

            await context.SaveChangesAsync();

            _attackerId = attacker.Id;
            _defenderId = defender.Id;
            _attackerCommandId = attacker.CommandId;
            _defenderCommandId = defender.CommandId;
        }

        // GenerateBattleMapHandler takes a context directly rather than a factory.
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton(DbFactory)
            .AddScoped(_ => DbFactory.CreateDbContext())
            .AddMediator(typeof(GetPlayersHandler).Assembly)
            .AddLogging()
            .BuildServiceProvider();

        _mediator = provider.GetRequiredService<IMediator>();
    }

    [Test, Description("One commit carries the whole attack - the Battle and its roster, history, lane and the attacker's first battle Turn, the attacker's move and payment, and both sides' deployment areas.")]
    public async Task ShouldCommitTheMoveTheBattleAndEveryDeploymentAreaTogetherAsync()
    {
        // The defender's Player controls the ground, so the Battle records whose tile was fought over.
        await SetTileControllerAsync(_targetTileId, _defendingPlayerId);

        ServiceResult<int> result = await StepAndCommenceAsync(RealBattleWriter(), _playerTurnId, MoveDirection.East);

        Assert.That(result.HasSucceeded, Is.True, () => FailureOf(result));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Battle battle = await verify.Battles.Include(b => b.BattleParticipants).SingleAsync(b => b.GameId == _gameId);
        List<BattleHistory> history = await verify.BattleHistory.Where(h => h.BattleId == battle.Id).OrderBy(h => h.TurnSequence).ToListAsync();

        int[] laneTurnOrder = await verify.TurnQueueParticipants
            .Where(p => p.TurnQueue.BattleId == battle.Id && p.TurnQueue.QueueType == TurnQueueType.Battle)
            .OrderBy(p => p.TurnOrder)
            .Select(p => p.PlayerId)
            .ToArrayAsync();

        PlayerTurn openBattleTurn = await verify.PlayerTurns.SingleAsync(t => t.TurnQueue.BattleId == battle.Id && t.EndedAt == null);

        UnitInstance attacker = await verify.UnitInstances.SingleAsync(u => u.Id == _attackerId);
        UnitInstance defender = await verify.UnitInstances.SingleAsync(u => u.Id == _defenderId);
        List<BattleUnit> battleUnits = await verify.BattleUnits.Where(unit => unit.BattleId == battle.Id).ToListAsync();
        MovementHistory moved = await verify.MovementHistory.SingleAsync(h => h.UnitInstanceId == _attackerId);

        long battleAllowance = await verify.CompiledUnitTemplates.Where(c => c.UnitTemplateId == attacker.UnitTemplateId).Select(c => c.BattlefieldMovementPoints).SingleAsync();

        BattleMapIndex battleMap = await verify.BattleMapIndex.SingleAsync(index => index.CampaignMapId == _targetTileId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue, Is.EqualTo(battle.Id), "The service hands back the Battle it started.");

            Assert.That(battle.CampaignMapTileId, Is.EqualTo(_targetTileId));
            Assert.That(battle.CommencedAtRoundNumber, Is.EqualTo(_roundNumber));
            Assert.That(battle.ConcludedAtRoundNumber, Is.Null);
            Assert.That(battle.OriginalTileStatus, Is.EqualTo(TileOwnershipStatus.Owned));
            Assert.That(battle.OriginalTileOwnerId, Is.EqualTo(_defendingPlayerId));
            Assert.That(battle.GlobalBattleName, Does.StartWith($"Battle {_roundNumber} between "));

            Assert.That(battle.BattleParticipants.Select(p => p.PlayerId), Is.EquivalentTo(new[] { _attackingPlayerId, _defendingPlayerId }));
            Assert.That(battle.BattleParticipants, Has.All.Property(nameof(BattleParticipant.IsStillInBattle)).True);

            Assert.That(history.Select(h => h.EventType), Is.EqualTo(new[] { BattleHistoryEventType.Commenced, BattleHistoryEventType.ParticipantJoined, BattleHistoryEventType.ParticipantJoined }));
            Assert.That(history.Select(h => h.ParticipantPlayerId), Is.EqualTo(new int?[] { null, _attackingPlayerId, _defendingPlayerId }), "The attacker's side joins first.");
            Assert.That(laneTurnOrder, Is.EqualTo(new[] { _attackingPlayerId, _defendingPlayerId }), "The Battle has its own lane, and the attacker moves first in it.");
            Assert.That((openBattleTurn.PlayerId, openBattleTurn.RoundNumber), Is.EqualTo((_attackingPlayerId, 1)), "The attacker takes battle Round 1 during the campaign Turn they attacked in.");

            Assert.That(attacker.CampaignMapTileId, Is.EqualTo(_targetTileId), "The attacker moved onto the tile it attacked.");
            Assert.That(attacker.CampaignMovementRemaining, Is.EqualTo(_STARTING_MOVEMENT - _ENTRY_COST), "And paid for the step.");
            Assert.That(moved.EventType, Is.EqualTo(ForceHistoryEventType.Moved));

            Assert.That(battleAllowance, Is.Positive);
            Assert.That(battleUnits.Select(unit => unit.UnitInstanceId), Is.EquivalentTo(new[] { attacker.Id, defender.Id }));
            Assert.That(battleUnits, Has.All.Matches<BattleUnit>(unit => unit.BattleMapTileId == null && unit.BattleGroupNumber == null && unit.BattleMovementRemaining == battleAllowance),
                "Both wait to be deployed whole, and Round 1 filled their battle movement.");
            Assert.That(battleUnits.Where(unit => unit.UnitInstanceId == attacker.Id).Select(unit => (unit.Size, unit.HealthyCount, unit.InjuredCount)),
                Is.EqualTo(new[] { (attacker.InitialStrength, attacker.HealthyCount, attacker.InjuredCount) }));

            Assert.That(battleMap.GenerationStatus, Is.EqualTo(MapCreationStatus.Complete));
            Assert.That((attacker.BattleId, defender.BattleId), Is.EqualTo(((int?)battle.Id, (int?)battle.Id)));
            Assert.That((attacker.DeploymentArea, defender.DeploymentArea), Is.EqualTo(((BattleDeploymentArea?)BattleDeploymentArea.West, (BattleDeploymentArea?)BattleDeploymentArea.East)),
                "Stepping East entered from the west, and the defender faces it.");
        }
    }

    [Test, Description("Attackers that came from different sides each keep their own edge, which surrounds the defenders in the centre.")]
    public async Task ShouldSaveEachAttackersOwnEdgeAsync()
    {
        int secondAttackerId;
        ServiceResult<int> result;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            BattleEngagement engagement = await EngagementAsync(context, _playerTurnId, MoveDirection.East);
            UnitInstance secondAttacker = NewSettler(_attackingPlayerId, _targetTileId, engagement.Attackers.Single().UnitTemplateId);

            context.UnitInstances.Add(secondAttacker);
            await context.SaveChangesAsync();
            secondAttackerId = secondAttacker.Id;

            result = await BuildService(RealBattleWriter()).CommenceAsync(context, engagement with
            {
                Attackers = [.. engagement.Attackers, secondAttacker],
                StepDirectionsByAttackerId = new Dictionary<int, MoveDirection> { [_attackerId] = MoveDirection.East, [secondAttackerId] = MoveDirection.North }
            });
        }

        Assert.That(result.HasSucceeded, Is.True, () => FailureOf(result));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        Dictionary<int, BattleDeploymentArea?> areas = await verify.UnitInstances.Where(u => u.DeploymentArea != null).ToDictionaryAsync(u => u.Id, u => u.DeploymentArea);

        Assert.That(areas, Is.EquivalentTo(new Dictionary<int, BattleDeploymentArea?>
        {
            [_attackerId] = BattleDeploymentArea.West,
            [secondAttackerId] = BattleDeploymentArea.South,
            [_defenderId] = BattleDeploymentArea.Centre
        }));
    }

    [TestCase(true, Description = "An attacker who owns the tile knows its ground, so they start with the whole battle map explored.")]
    [TestCase(false, Description = "A defender who owns the tile starts with it explored, as of their own last Turn rather than the attacker's.")]
    public async Task ShouldExploreTheWholeMapForTheTilesOwnerAsync(bool isAttackerTheOwner)
    {
        int defenderTurnId = await AddEndedTurnAsync(_defendingPlayerId);

        (int ownerId, int otherId, int ownerTurnId) = isAttackerTheOwner
            ? (_attackingPlayerId, _defendingPlayerId, _playerTurnId)
            : (_defendingPlayerId, _attackingPlayerId, defenderTurnId);

        await SetTileControllerAsync(_targetTileId, ownerId);

        ServiceResult<int> result = await StepAndCommenceAsync(RealBattleWriter(), _playerTurnId, MoveDirection.East);

        Assert.That(result.HasSucceeded, Is.True, () => FailureOf(result));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        BattleMapIndex battleMap = await verify.BattleMapIndex.SingleAsync(index => index.CampaignMapId == _targetTileId);
        Dictionary<int, BattleMap> tilesById = await verify.BattleMap.Where(tile => tile.BattleMapIndexId == battleMap.Id).ToDictionaryAsync(tile => tile.Id);

        List<PlayerBattleMap> ownerView = await verify.PlayerBattleMaps.Where(view => view.PlayerId == ownerId).ToListAsync();
        List<PlayerBattleMap> otherView = await verify.PlayerBattleMaps.Where(view => view.PlayerId == otherId).ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ownerView, Has.Count.EqualTo(_BATTLE_MAP_SIZE * _BATTLE_MAP_SIZE), "One row per battle tile for the owner.");
            Assert.That(otherView, Has.Count.EqualTo(_BATTLE_MAP_SIZE * _BATTLE_MAP_SIZE), "And for the other side.");
            Assert.That(await verify.PlayerBattleMaps.AnyAsync(view => view.PlayerId == _bystandingPlayerId), Is.False, "A Player with no part in the Battle has no view of its map.");

            Assert.That(ownerView.Concat(otherView), Has.All.Matches<PlayerBattleMap>(view =>
                view.GameId == _gameId
                && view.BattleMapIndexId == battleMap.Id
                && view.XCoord == tilesById[view.BattleMapId].XCoord
                && view.YCoord == tilesById[view.BattleMapId].YCoord),
                "Every row describes a tile of the map the Battle is fought on.");

            Assert.That(ownerView, Has.All.Matches<PlayerBattleMap>(view =>
                view.BiomeTypeId == tilesById[view.BattleMapId].BiomeTypeId
                && view.AltitudeLevel == tilesById[view.BattleMapId].AltitudeLevel
                && view.FirstSeenOnTurnId == ownerTurnId
                && view.LastSeenOnTurnId == ownerTurnId),
                "The owner has explored the whole battle map.");

            Assert.That(otherView, Has.All.Matches<PlayerBattleMap>(view => IsUnexplored(view)), "The other side has explored none of it.");
        }
    }

    [TestCase(false, Description = "On unowned ground neither side knows the battlefield.")]
    [TestCase(true, Description = "A tile owned by somebody not fighting reveals nothing, to them or to either side.")]
    public async Task ShouldExploreNothingWhenNoSideOwnsTheTileAsync(bool isBystanderTheOwner)
    {
        if (isBystanderTheOwner)
        {
            await SetTileControllerAsync(_targetTileId, _bystandingPlayerId);
        }

        await AssertNobodyHasExploredAsync(await StepAndCommenceAsync(RealBattleWriter(), _playerTurnId, MoveDirection.East));
    }

    [Test, Description("Claiming a tile is not owning it, so a claim alone does not reveal the battlefield.")]
    public async Task ShouldNotTreatAClaimAsOwnershipAsync()
    {
        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.CampaignMapClaims.Add(new CampaignMapClaim { CampaignMapId = _targetTileId, PlayerId = _attackingPlayerId, GameId = _gameId });
            await seed.SaveChangesAsync();
        }

        await AssertNobodyHasExploredAsync(await StepAndCommenceAsync(RealBattleWriter(), _playerTurnId, MoveDirection.East));
    }

    [Test, Description("When the Battle's history cannot be written, the move, the deployment areas and every side's view of the map roll back with it, so a Force is never left on the tile unrecorded.")]
    public async Task ShouldRollBackTheMoveWhenTheBattleCannotBeRecordedAsync()
    {
        // An allocator that answers for a Turn that does not exist. The first save - the Battle, and with it the staged move and deployment areas - succeeds, and then the history rows break
        // the Player Turn foreign key: the second of the two saves failing, inside the one transaction.
        IPlayerTurnService lyingAllocator = Substitute.For<IPlayerTurnService>();

        lyingAllocator.AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), _MISSING_PLAYER_TURN_ID, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<TurnSequenceBlock>.Succeed(new TurnSequenceBlock(1, 3)));

        var writer = new BattleLifecycleWriter(NullLogger<BattleLifecycleWriter>.Instance, lyingAllocator);

        ServiceResult<int> result = await StepAndCommenceAsync(writer, _MISSING_PLAYER_TURN_ID, MoveDirection.East);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        UnitInstance attacker = await verify.UnitInstances.SingleAsync(u => u.Id == _attackerId);
        UnitInstance defender = await verify.UnitInstances.SingleAsync(u => u.Id == _defenderId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(await verify.Battles.AnyAsync(b => b.GameId == _gameId), Is.False, "The Battle's own insert was rolled back.");
            Assert.That(await verify.TurnQueues.AnyAsync(q => q.GameId == _gameId && q.QueueType == TurnQueueType.Battle), Is.False, "And its lane with it.");
            Assert.That(attacker.CampaignMapTileId, Is.EqualTo(_originTileId), "The move flushed with it was rolled back too.");
            Assert.That(attacker.CampaignMovementRemaining, Is.EqualTo(_STARTING_MOVEMENT), "And so was the payment.");
            Assert.That(await verify.MovementHistory.AnyAsync(h => h.UnitInstanceId == _attackerId), Is.False);
            Assert.That((attacker.BattleId, attacker.DeploymentArea), Is.EqualTo(((int?)null, (BattleDeploymentArea?)null)));
            Assert.That((defender.BattleId, defender.DeploymentArea), Is.EqualTo(((int?)null, (BattleDeploymentArea?)null)));
            Assert.That(await verify.PlayerBattleMaps.AnyAsync(), Is.False, "The views written before the Battle was recorded rolled back with it.");

            // The map commits on its own before any of this, and is left for the next Battle here to reuse.
            Assert.That(await verify.BattleMapIndex.AnyAsync(index => index.CampaignMapId == _targetTileId && index.GenerationStatus == MapCreationStatus.Complete), Is.True);
        }
    }

    [Test, Description("A battle map that cannot be generated refuses the attack before anything is written, so the Force does not move onto a tile it cannot fight on.")]
    public async Task ShouldRefuseTheAttackWhenTheBattleMapCannotBeGeneratedAsync()
    {
        _mediator = Substitute.For<IMediator>();
        _mediator.Send(Arg.Any<GenerateBattleMapRequest>(), Arg.Any<CancellationToken>()).Returns(ServiceResult<int>.Fail("No battle map today."));

        ServiceResult<int> result = await StepAndCommenceAsync(RealBattleWriter(), _playerTurnId, MoveDirection.East);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        UnitInstance attacker = await verify.UnitInstances.SingleAsync(u => u.Id == _attackerId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("battlefield could not be prepared"));
            Assert.That(await verify.Battles.AnyAsync(b => b.GameId == _gameId), Is.False);
            Assert.That(await verify.BattleMapIndex.AnyAsync(index => index.CampaignMapId == _targetTileId), Is.False);
            Assert.That(attacker.CampaignMapTileId, Is.EqualTo(_originTileId));
            Assert.That(attacker.BattleId, Is.Null);
        }
    }

    [Test, Description("Each side records whether it had spotted the enemy when the Battle began, counting a spotting the starting step has staged but not yet saved.")]
    public async Task ShouldRecordWhichSidesHadSightAtCommencementAsync()
    {
        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.PlayerSpottedForces.Add(Spotting(_attackingPlayerId, _defenderCommandId));
            await seed.SaveChangesAsync();
        }

        ServiceResult<int> result = await StepAndCommenceAsync(
            RealBattleWriter(),
            _playerTurnId,
            MoveDirection.East,
            context => context.PlayerSpottedForces.Add(Spotting(_defendingPlayerId, _attackerCommandId)));

        Assert.That(result.HasSucceeded, Is.True, () => FailureOf(result));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Dictionary<int, bool> hadSightByPlayerId = await verify.BattleParticipants
            .Where(participant => participant.BattleId == result.SuccessValue)
            .ToDictionaryAsync(participant => participant.PlayerId, participant => participant.HadSightAtCommencement);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(hadSightByPlayerId[_attackingPlayerId], Is.True, "Spotted in an earlier Round.");
            Assert.That(hadSightByPlayerId[_defendingPlayerId], Is.True, "Spotted on the step itself, staged alongside it.");
        }
    }

    [Test, Description("A side that had spotted none of the enemy was caught unawares, which is what later ambush rules read.")]
    public async Task ShouldRecordNoSightForASideThatHadSpottedNobodyAsync()
    {
        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.PlayerSpottedForces.Add(Spotting(_attackingPlayerId, _defenderCommandId));
            await seed.SaveChangesAsync();
        }

        ServiceResult<int> result = await StepAndCommenceAsync(RealBattleWriter(), _playerTurnId, MoveDirection.East);

        Assert.That(result.HasSucceeded, Is.True, () => FailureOf(result));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Dictionary<int, bool> hadSightByPlayerId = await verify.BattleParticipants
            .Where(participant => participant.BattleId == result.SuccessValue)
            .ToDictionaryAsync(participant => participant.PlayerId, participant => participant.HadSightAtCommencement);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(hadSightByPlayerId[_attackingPlayerId], Is.True);
            Assert.That(hadSightByPlayerId[_defendingPlayerId], Is.False);
        }
    }

    [Test, Description("A later Battle on the same tile fights on the map the first one generated, rather than generating a second copy, and each side keeps the view of it they already had.")]
    public async Task ShouldReuseTheTilesBattleMapForALaterBattleAsync()
    {
        ServiceResult<int> first = await StepAndCommenceAsync(RealBattleWriter(), _playerTurnId, MoveDirection.East);

        Assert.That(first.HasSucceeded, Is.True, () => FailureOf(first));

        // Stand in for the first Battle ending: concluded, and both Forces out of it. Nothing in play concludes a Battle yet.
        await using (AscendantEmpireContext edit = await DbFactory.CreateDbContextAsync())
        {
            await edit.Battles.Where(b => b.Id == first.SuccessValue).ExecuteUpdateAsync(set => set.SetProperty(b => b.ConcludedAtRoundNumber, _roundNumber));
            await edit.UnitInstances.Where(u => u.GameId == _gameId).ExecuteUpdateAsync(set => set.SetProperty(u => u.BattleId, (int?)null));

            // The defender comes away from the first Battle remembering one corner of the field, which the second Battle must neither forget nor duplicate.
            await edit.PlayerBattleMaps
                .Where(view => view.PlayerId == _defendingPlayerId && view.XCoord == 0 && view.YCoord == 0)
                .ExecuteUpdateAsync(set => set.SetProperty(view => view.FirstSeenOnTurnId, (int?)_playerTurnId));
        }

        // Both Forces are on the target tile now, so the second fight needs no step - only the engagement itself.
        ServiceResult<int> second;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            second = await BuildService(RealBattleWriter()).CommenceAsync(context, await EngagementAsync(context, _playerTurnId, MoveDirection.West));
        }

        Assert.That(second.HasSucceeded, Is.True, () => FailureOf(second));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(second.SuccessValue, Is.Not.EqualTo(first.SuccessValue), "A second Battle was started.");
            Assert.That(await verify.BattleMapIndex.CountAsync(index => index.CampaignMapId == _targetTileId), Is.EqualTo(1), "On the one map.");
            Assert.That(await verify.BattleMap.CountAsync(), Is.EqualTo(_BATTLE_MAP_SIZE * _BATTLE_MAP_SIZE), "No second set of tiles was written.");

            Assert.That(await verify.PlayerBattleMaps.CountAsync(view => view.PlayerId == _attackingPlayerId), Is.EqualTo(_BATTLE_MAP_SIZE * _BATTLE_MAP_SIZE), "No second set of views for the attacker.");
            Assert.That(await verify.PlayerBattleMaps.CountAsync(view => view.PlayerId == _defendingPlayerId), Is.EqualTo(_BATTLE_MAP_SIZE * _BATTLE_MAP_SIZE), "Nor for the defender.");
            Assert.That(await verify.PlayerBattleMaps.CountAsync(view => view.PlayerId == _defendingPlayerId && view.FirstSeenOnTurnId != null), Is.EqualTo(1),
                "The defender still remembers the corner they explored, and has been shown nothing more.");
        }
    }

    // ---------------------------------------------------------------------

    [Test, Description("A tile holds one Unit Type, so a Command starts with a group for each of its types, and Units of one type stay together.")]
    public async Task ShouldGiveEachUnitTypeOfACommandItsOwnGroupAsync()
    {
        UnitInstance[] attackers;
        ServiceResult<int> result;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            BattleEngagement engagement = await EngagementAsync(context, _playerTurnId, MoveDirection.East);
            int templateId = engagement.Attackers.Single().UnitTemplateId;
            int otherTemplateId = await context.CompiledUnitTemplates.Where(compiled => compiled.UnitTemplateId != templateId).Select(compiled => compiled.UnitTemplateId).FirstAsync();

            attackers =
            [
                .. engagement.Attackers,
                NewUnit(_attackingPlayerId, _targetTileId, otherTemplateId, _attackerCommandId),
                NewUnit(_attackingPlayerId, _targetTileId, templateId, _attackerCommandId)
            ];

            context.UnitInstances.AddRange(attackers.Skip(1));
            await context.SaveChangesAsync();

            result = await BuildService(RealBattleWriter()).CommenceAsync(context, engagement with
            {
                Attackers = attackers,
                StepDirectionsByAttackerId = attackers.ToDictionary(attacker => attacker.Id, _ => MoveDirection.East)
            });
        }

        Assert.That(result.HasSucceeded, Is.True, () => FailureOf(result));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        Dictionary<int, int?> groupNumbersByUnitId = await verify.BattleUnits.ToDictionaryAsync(unit => unit.UnitInstanceId, unit => unit.BattleGroupNumber);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(groupNumbersByUnitId[attackers[1].Id], Is.Not.EqualTo(groupNumbersByUnitId[attackers[0].Id]));
            Assert.That(groupNumbersByUnitId[attackers[2].Id], Is.EqualTo(groupNumbersByUnitId[attackers[0].Id]));
        }
    }

    [Test, Description("Every Unit starts in its Command's campaign mode, whichever that is, except a builder, which is Unafraid whatever its Command holds.")]
    public async Task ShouldStartEachUnitInItsCommandsMovementModeAsync()
    {
        Dictionary<int, MovementMode> expectedModes;
        ServiceResult<int> result;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            BattleEngagement engagement = await EngagementAsync(context, _playerTurnId, MoveDirection.East);
            int templateId = engagement.Attackers.Single().UnitTemplateId;

            UnitInstance[] attackers = [.. Enum.GetValues<MovementMode>().Select(mode => NewSettlerInMode(_attackingPlayerId, templateId, mode))];
            UnitInstance builder = NewSettlerInMode(_defendingPlayerId, templateId, MovementMode.Stealth);
            builder.BuildingStructureInstance = NewBuildingSite();

            context.UnitInstances.AddRange([.. attackers, builder]);
            await context.SaveChangesAsync();

            expectedModes = attackers.ToDictionary(attacker => attacker.Id, attacker => attacker.Command!.MovementMode);
            expectedModes.Add(builder.Id, MovementMode.Unafraid);

            result = await BuildService(RealBattleWriter()).CommenceAsync(context, engagement with
            {
                Attackers = attackers,
                Defenders = [builder],
                StepDirectionsByAttackerId = attackers.ToDictionary(attacker => attacker.Id, _ => MoveDirection.East)
            });
        }

        Assert.That(result.HasSucceeded, Is.True, () => FailureOf(result));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Assert.That(await verify.BattleUnits.ToDictionaryAsync(unit => unit.UnitInstanceId, unit => unit.MovementMode), Is.EquivalentTo(expectedModes));
    }

    private UnitInstance NewSettlerInMode(int playerId, int templateId, MovementMode mode)
    {
        UnitInstance unit = NewSettler(playerId, _targetTileId, templateId);
        unit.Command!.MovementMode = mode;

        return unit;
    }

    private StructureInstance NewBuildingSite()
    {
        return new StructureInstance
        {
            GameId = _gameId,
            CampaignMapTileId = _targetTileId,
            Structure = new Structure
            {
                Code = "building_site",
                Name = "Building Site",
                RequiresSlotType = TileSlotType.Primary,
                AllowedPositions = PositionOnTile.WholeTile,
                CanBeBuiltOnCampaignMap = true,
                CanBeBuiltOnBattleMap = false,
                DualMapBuildTrigger = false,
                BuildPointsRequired = 100,
                SightRange = 2,
                SightDirection = DetectionDirection.FullRadius,
                Asserts = StructureAssertion.Owned,
                MapImagePath = "site.png",
                FullImagePath = "site-full.png"
            },
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = _defendingPlayerId,
            CreatedOnTurnId = 0,
            BuildPointsPerTurn = 10
        };
    }

    /// <summary>
    /// Stages the attacker's step exactly as the step handler does - moved through the real lifecycle writer and paid for - and then commences the Battle on the same context.
    /// </summary>
    /// <param name="battlePlayerTurnId">The Turn the Battle is recorded against, which a test may point at a missing one to make the second save fail.</param>
    /// <param name="stageBeforeCommencing">Anything else to stage on the context alongside the step, as the step's spotting rolls do.</param>
    private async Task<ServiceResult<int>> StepAndCommenceAsync(
        IBattleLifecycleWriter battleWriter,
        int battlePlayerTurnId,
        MoveDirection stepDirection,
        Action<AscendantEmpireContext>? stageBeforeCommencing = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        BattleEngagement engagement = await EngagementAsync(context, battlePlayerTurnId, stepDirection);

        UnitInstance attacker = engagement.Attackers.Single();

        ServiceResultBase moveResult = await RealForceWriter().MoveAsync(context, [attacker], _targetTileId, _playerTurnId);

        Assert.That(moveResult.HasSucceeded, Is.True, () => string.Join("; ", moveResult.Errors));

        attacker.CampaignMovementRemaining -= _ENTRY_COST;

        stageBeforeCommencing?.Invoke(context);

        return await BuildService(battleWriter).CommenceAsync(context, engagement);
    }

    /// <summary>Loads both Forces tracked on the given context and describes the attack between them.</summary>
    private async Task<BattleEngagement> EngagementAsync(AscendantEmpireContext context, int playerTurnId, MoveDirection stepDirection)
    {
        UnitInstance attacker = await context.UnitInstances.SingleAsync(u => u.Id == _attackerId);
        List<UnitInstance> defenders = await context.UnitInstances.Where(u => u.Id == _defenderId).ToListAsync();

        return new BattleEngagement
        {
            GameId = _gameId,
            Attackers = [attacker],
            Defenders = defenders,
            CampaignMapTileId = _targetTileId,
            StepDirectionsByAttackerId = new Dictionary<int, MoveDirection> { [_attackerId] = stepDirection },
            RoundNumber = _roundNumber,
            PlayerTurnId = playerTurnId
        };
    }

    private BattleEngagementService BuildService(IBattleLifecycleWriter battleWriter)
    {
        // The real ownership reader, not a stub: it is three projected queries over the per-test database, and what it resolves is what the Battle records as the tile's
        // original status - so a stub would pin nothing about the status these tests save.
        return new BattleEngagementService(
            _engagementLogger,
            _mediator,
            battleWriter,
            new PlayerBattleMapService(NullLogger<PlayerBattleMapService>.Instance),
            new CampaignOwnershipReader(),
            new SpottedForceReader(),
            new CampaignTurnService(NullLogger<CampaignTurnService>.Instance, DbFactory),
            BattleRoundServiceTests.CreateService(DbFactory));
    }

    private async Task AssertNobodyHasExploredAsync(ServiceResult<int> result)
    {
        Assert.That(result.HasSucceeded, Is.True, () => FailureOf(result));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        List<PlayerBattleMap> views = await verify.PlayerBattleMaps.ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(views.Select(view => view.PlayerId).Distinct(), Is.EquivalentTo(new[] { _attackingPlayerId, _defendingPlayerId }));
            Assert.That(views, Has.All.Matches<PlayerBattleMap>(view => IsUnexplored(view)));
        }
    }

    /// <summary>Gives a Player a finished Turn from the Round before, and returns its id.</summary>
    private async Task<int> AddEndedTurnAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerTurn turn = new()
        {
            TurnQueueId = await context.PlayerTurns.Where(open => open.Id == _playerTurnId).Select(open => open.TurnQueueId).SingleAsync(),
            PlayerId = playerId,
            RoundNumber = _roundNumber - 1,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-2),
            EndedAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        context.PlayerTurns.Add(turn);
        await context.SaveChangesAsync();

        return turn.Id;
    }

    private static bool IsUnexplored(PlayerBattleMap view)
    {
        return view.BiomeTypeId == BiomeType.Unknown && view.AltitudeLevel == null && view.FirstSeenOnTurnId == null && view.LastSeenOnTurnId == null;
    }

    private PlayerSpottedForce Spotting(int playerId, int commandId)
    {
        return new PlayerSpottedForce
        {
            GameId = _gameId,
            PlayerId = playerId,
            CommandId = commandId,
            SpottedAtRound = _roundNumber,
            SpottedOnPlayerTurnId = null,
            SpottedAtTurnSequence = 0
        };
    }

    /// <summary>
    /// A failed result's errors, together with whatever exception the service logged, since its catch-all reports only a generic error and would otherwise hide the cause.
    /// </summary>
    private string FailureOf(ServiceResultBase result)
    {
        return $"{string.Join("; ", result.Errors)}\nLogged exception: {_engagementLogger.LastException}";
    }

    /// <summary>The Battle writer over the real allocator, on the per-test database.</summary>
    private BattleLifecycleWriter RealBattleWriter()
    {
        return new BattleLifecycleWriter(NullLogger<BattleLifecycleWriter>.Instance, new PlayerTurnService(NullLogger<PlayerTurnService>.Instance, DbFactory));
    }

    /// <summary>The Force writer over the real allocator, on the per-test database.</summary>
    private ForceLifecycleWriter RealForceWriter()
    {
        return new ForceLifecycleWriter(
            NullLogger<ForceLifecycleWriter>.Instance,
            new PlayerTurnService(NullLogger<PlayerTurnService>.Instance, DbFactory),
            new AssetBankProvisioningService(
                NullLogger<AssetBankProvisioningService>.Instance,
                new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance)));
    }

    /// <summary>A new, unsaved settler with a full turn and a bit of movement.</summary>
    private UnitInstance NewSettler(int playerId, int tileId, int settlerTemplateId)
    {
        return NewUnit(playerId, tileId, settlerTemplateId, commandId: null);
    }

    /// <param name="commandId">An existing Command to join, or null for one of its own.</param>
    private UnitInstance NewUnit(int playerId, int tileId, int templateId, int? commandId)
    {
        UnitInstance unit = new()
        {
            GameId = _gameId,
            PlayerId = playerId,
            PopulationAssetId = _civiliansAssetId,
            NationalityPlayerId = playerId,
            CampaignMapTileId = tileId,
            UnitTemplateId = templateId,
            InitialStrength = _SETTLER_SIZE,
            HealthyCount = _SETTLER_SIZE,
            InjuredCount = 0,
            CampaignMovementRemaining = _STARTING_MOVEMENT
        };

        return TestUnits.WithCommand(unit, commandId);
    }

    private async Task<int> TileIdAsync(AscendantEmpireContext context, int x, int y)
    {
        return await context.CampaignMaps.Where(t => t.GameId == _gameId && t.XCoord == x && t.YCoord == y).Select(t => t.CampaignMapId).SingleAsync();
    }

    private async Task SetTileControllerAsync(int tileId, int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await context.CampaignMaps.Where(t => t.CampaignMapId == tileId).ExecuteUpdateAsync(set => set.SetProperty(t => t.OwnedByPlayerId, (int?)playerId));
    }
}
