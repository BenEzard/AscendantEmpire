using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.ForceOrders.Movement.Strategies;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Players.Handlers;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Maps.CampaignMaps;

/// <summary>
/// Integration tests for the campaign map a player actually receives, focused on whether their units
/// come back with it.
/// </summary>
/// <remarks>
/// <para>
/// This is the regression test for units being invisible on the map. Forces are stored against the
/// world map, the sight pipeline works in the player's own map, and the handler converts between the
/// two. That conversion used to add the constant 1 where it needed the game's world-map offset, so it
/// asked for tile ids belonging to no game at all and every tile came back with an empty Force list.
/// It looked correct only for the very first game created, whose map does happen to start at id 1.
/// </para>
/// <para>
/// Every test here therefore sets up a throwaway game first, so the game under test is never the one
/// sitting at offset 1.
/// </para>
/// <para>
/// Runs at the SqlServer tier: game setup writes both maps with raw SQL, and the exploration stamp uses
/// <c>ExecuteUpdateAsync</c>, neither of which an in-memory provider can execute.
/// </para>
/// </remarks>
[TestFixture]
internal class PlayerCampaignMapForceVisibilityTests : GameSqlServerTestBase
{
    private const int _MAP_WIDTH = 4;
    private const int _MAP_HEIGHT = 3;

    private IMediator _mediator = null!;

    [SetUp]
    public void SetUpMediator()
    {
        // A real mediator, so the request goes through the same handler chain the API uses.
        // The campaign-map handlers take a context directly rather than a factory, hence both registrations.
        // GetGameContextHandler delegates its query to IGameContextService, which AddMediator does not register, so that goes in by hand.
        // The movement domain strategies are registered for the same reason as in PlayerCampaignMapExplorationTests: the map read consults them for
        // any Observer dense terrain has blinded, and an IEnumerable dependency resolves to an empty set rather than failing when they are missing.
        // The real turn service, because the map read stamps what the Player saw with a Turn it resolves through it; a substitute would hand back a Turn id no row has.
        // The real field-of-view service and its reader, because which Tiles an Observer sees decides which Forces come back.
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton(DbFactory)
            .AddScoped(_ => DbFactory.CreateDbContext())
            .AddScoped<IGameContextService, GameContextService>()
            .AddSingleton<ICampaignTurnService>(new CampaignTurnService(NullLogger<CampaignTurnService>.Instance, DbFactory))
            .AddScoped<ISightDataReader, SightDataReader>()
            .AddScoped<IFieldOfViewService, FieldOfViewService>()
            // The map read describes the rivers on every Tile it hands back, so the handler cannot be constructed without this.
            .AddScoped<ICampaignRiverReader, CampaignRiverReader>()
            .AddScoped<ICampaignOwnershipReader, CampaignOwnershipReader>()
            // A rival's Force is shown only once spotted, so which of them come back is decided by these.
            .AddScoped<ICoalitionResolver, SoloCoalitionResolver>()
            .AddScoped<ISpottedForceReader, SpottedForceReader>()
            .AddScoped<IPlayerRelationshipReader, PlayerRelationshipReader>()
            .AddScoped<IMovementDomainStrategy, LandMovementStrategy>()
            .AddScoped<IMovementDomainStrategy, WaterMovementStrategy>()
            .AddScoped<IMovementDomainStrategy, BelowWaterMovementStrategy>()
            .AddScoped<IMovementDomainStrategy, AirMovementStrategy>()
            .AddScoped<IMovementDomainStrategy, NearEarthOrbitMovementStrategy>()
            // The map read accrues Exploration experience for newly uncovered ground, so the handler cannot be constructed without the allocator.
            .AddScoped<IExperienceAllocator, ExperienceAllocator>()
            .AddMediator(typeof(GetPlayersHandler).Assembly)
            .AddLogging()
            .BuildServiceProvider();

        _mediator = provider.GetRequiredService<IMediator>();
    }

    private SetupGameRequest BuildRequest(string gameName)
    {
        return new SetupGameRequest(
            GalleryMapId: _galleryIndexId,
            GameName: gameName,
            NumberOfPlayers: 2,
            BattleMapSize: 50,
            GenerationSeed: null);
    }

    private async Task<int> SetupGameAsync(string gameName)
    {
        ServiceResultBase.ServiceResult<int> result = await _service.SetupGameAsync(BuildRequest(gameName), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        // Setup leaves the Game waiting for its slots to be claimed. These tests are about what happens *during* a Game, and the queries
        // they exercise only look at Games in progress, so start it rather than claiming seats that are beside the point here.
        await StartGameAsync(result.SuccessValue);

        // The map read stamps what the Player saw with a Turn and refuses a Game that has none, so open the first Player's Turn as play would have.
        await OpenFirstPlayerTurnAsync(result.SuccessValue);

        return result.SuccessValue;
    }

    /// <summary>
    /// Seeds two games and returns the second one, which is the interesting case: its map is numbered
    /// from an offset well past 1.
    /// </summary>
    private async Task<int> SetupSecondGameAsync()
    {
        await SeedGameAsync(mapWidth: _MAP_WIDTH, mapHeight: _MAP_HEIGHT, numberOfPlayers: 2);

        await SetupGameAsync("Throwaway First Game");

        return await SetupGameAsync("Game Under Test");
    }

    [Test, Description("A player's own starting units come back on the tile they are standing on, in a game whose map does not start at tile id 1.")]
    public async Task PlayerSeesTheirOwnStartingForcesAsync()
    {
        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();

        GameIndex game = await setup.GameIndex.SingleAsync(g => g.Id == gameId);
        Player player = await setup.Players.Where(p => p.GameId == gameId).OrderBy(p => p.Id).FirstAsync();

        List<UnitInstance> expectedForces = await setup.UnitInstances
            .Where(t => t.GameId == gameId && t.PlayerId == player.Id)
            .ToListAsync();

        CampaignMap startTile = await setup.CampaignMaps.SingleAsync(cm => cm.CampaignMapId == expectedForces[0].CampaignMapTileId);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<ObserverSight>> result =
            await _mediator.Send(new GetPlayerCampaignMapRequest(gameId, player.Id, LoadWholeMap: true));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        List<ObservedForce> forcesOnStartTile =
        [
            .. result.SuccessValue!
                .SelectMany(observer => observer.SeenTiles)
                .Where(tile => tile.XCoord == startTile.XCoord && tile.YCoord == startTile.YCoord)
                .SelectMany(tile => tile.Forces)
        ];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(game.CampaignMapOffsetId, Is.GreaterThan(1), "The game under test must not be the one whose map starts at id 1.");
            Assert.That(expectedForces, Is.Not.Empty, "Game setup spawns starting units.");

            Assert.That(forcesOnStartTile.Select(t => t.Id).Distinct(), Is.EquivalentTo(expectedForces.Select(t => t.Id)),
                "Every starting unit is reported on the tile it occupies.");

            Assert.That(forcesOnStartTile, Has.All.Property(nameof(ObservedForce.OwnerPlayerId)).EqualTo(player.Id));
        }
    }

    [Test, Description("A Force whose template compiles to no Sight at all reveals only the tile it occupies, rather than falling back to another stat.")]
    public async Task ForceWithNoCompiledSightSeesOnlyItsOwnTileAsync()
    {
        int gameId = await SetupSecondGameAsync();

        // Sight is nullable with no default and no backfill, so an un-authored catalogue compiles to a
        // TotalSight of zero. That is the state of every existing Unit until someone sets a Sight value in the
        // Entity Setup Tool, so it is worth pinning what the map does with it.
        await using (AscendantEmpireContext blind = await DbFactory.CreateDbContextAsync())
        {
            await blind.CompiledUnitTemplates.ExecuteUpdateAsync(setters => setters.SetProperty(c => c.TotalSight, 0));
        }

        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();
        Player player = await setup.Players.Where(p => p.GameId == gameId).OrderBy(p => p.Id).FirstAsync();

        // LoadWholeMap would add a terrain-only pseudo-observer covering the entire map, which would drown out
        // the very thing under test.
        ServiceResultBase.ServiceResult<IReadOnlyCollection<ObserverSight>> result =
            await _mediator.Send(new GetPlayerCampaignMapRequest(gameId, player.Id, LoadWholeMap: false));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        List<ObserverSight> unitObservers = [.. result.SuccessValue!.Where(observer => observer.RecordType == RecordType.Unit)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(unitObservers, Is.Not.Empty, "The player's starting units should still be observers, just blind ones.");

            // The seeded map is uniformly Flat grassland, so no elevation bonus can lift a zero range off the floor.
            Assert.That(unitObservers, Has.All.Property(nameof(ObserverSight.SeenTiles)).Count.EqualTo(1),
                "A Unit with no Sight still sees the tile it stands on, and nothing beyond it.");

            Assert.That(
                unitObservers.All(observer => observer.SeenTiles.Single().XCoord == observer.Location.X
                    && observer.SeenTiles.Single().YCoord == observer.Location.Y),
                Is.True,
                "The single seen tile is the occupied one.");
        }
    }

    [Test, Description("Force strengths survive the trip to the client, so the units render with the counts they were spawned with.")]
    public async Task ReportedForcesCarryTheirStrengthAsync()
    {
        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();

        Player player = await setup.Players.Where(p => p.GameId == gameId).OrderBy(p => p.Id).FirstAsync();

        Dictionary<int, UnitInstance> forcesById = await setup.UnitInstances
            .Where(t => t.GameId == gameId && t.PlayerId == player.Id)
            .ToDictionaryAsync(t => t.Id);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<ObserverSight>> result =
            await _mediator.Send(new GetPlayerCampaignMapRequest(gameId, player.Id, LoadWholeMap: true));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        List<ObservedForce> reportedForces =
        [
            .. result.SuccessValue!
                .SelectMany(observer => observer.SeenTiles)
                .SelectMany(tile => tile.Forces)
                .Where(force => forcesById.ContainsKey(force.Id))
        ];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(reportedForces, Is.Not.Empty);

            foreach (ObservedForce reported in reportedForces.DistinctBy(t => t.Id))
            {
                UnitInstance expected = forcesById[reported.Id];

                Assert.That(reported.HealthyTroops, Is.EqualTo(expected.HealthyCount));
                Assert.That(reported.InjuredTroops, Is.EqualTo(expected.InjuredCount));
                Assert.That(reported.InitialStrength, Is.EqualTo(expected.InitialStrength));
                Assert.That(reported.UnitTemplateId, Is.EqualTo(expected.UnitTemplateId));
            }
        }
    }

    [Test, Description("A Force's remaining movement and mode are reported to the player who owns it and masked to null for a rival's Force standing in sight.")]
    public async Task ReportedForcesCarryOwnMovementAndMaskARivalsAsync()
    {
        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();

        List<Player> players = await setup.Players.Where(p => p.GameId == gameId).OrderBy(p => p.Id).ToListAsync();
        Player viewer = players[0];
        Player rival = players[1];

        List<UnitInstance> viewerForces = await setup.UnitInstances
            .Where(u => u.GameId == gameId && u.PlayerId == viewer.Id)
            .OrderBy(u => u.Id)
            .ToListAsync();

        UnitInstance rivalForce = await setup.UnitInstances
            .Where(u => u.GameId == gameId && u.PlayerId == rival.Id)
            .OrderBy(u => u.Id)
            .FirstAsync();

        // Setup spawns every Force holding its full campaign allowance (F-9), so left alone they would all report
        // true. Both states are set by hand here, otherwise the projection would look correct while simply
        // echoing whatever the spawn defaults happen to be.
        foreach (UnitInstance spentForce in viewerForces)
        {
            spentForce.CampaignMovementRemaining = 0;
        }

        UnitInstance movingForce = viewerForces[0];
        movingForce.CampaignMovementRemaining = ScaledAmount.Scale;

        // Park the rival on the viewer's own tile so it is certainly observed. Left where it spawned, the masking
        // assertion would pass vacuously on any map where the rival happened to start out of sight.
        // Through the change tracker, because the property is init-only - the lifecycle writer is the only production code allowed to move a Force. This fixture is about what the map read
        // reports, not about how the rival got there, so it places the rival directly rather than stepping it.
        setup.Entry(rivalForce).Property(f => f.CampaignMapTileId).CurrentValue = movingForce.CampaignMapTileId;
        rivalForce.CampaignMovementRemaining = ScaledAmount.Scale;

        int[] commandIds = [movingForce.CommandId, rivalForce.CommandId];

        foreach (Command command in await setup.Commands.Where(command => commandIds.Contains(command.Id)).ToListAsync())
        {
            command.MovementMode = MovementMode.ForcedMarch;
        }

        await setup.SaveChangesAsync();

        // Spotted, so the masking is what decides the answer rather than the rival being hidden altogether.
        await SpotAsync(gameId, viewer.Id, rivalForce.CommandId);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<ObserverSight>> result =
            await _mediator.Send(new GetPlayerCampaignMapRequest(gameId, viewer.Id, LoadWholeMap: true));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        List<ObservedForce> reportedForces =
        [
            .. result.SuccessValue!
                .SelectMany(observer => observer.SeenTiles)
                .SelectMany(tile => tile.Forces)
                .DistinctBy(force => force.Id)
        ];

        ObservedForce? reportedMovingForce = reportedForces.SingleOrDefault(force => force.Id == movingForce.Id);
        ObservedForce? reportedRivalForce = reportedForces.SingleOrDefault(force => force.Id == rivalForce.Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(reportedMovingForce, Is.Not.Null, "The viewer sees their own Force.");
            Assert.That(reportedMovingForce!.HasCampaignMovementRemaining, Is.True, "The viewer is told their own Force can still move.");

            foreach (ObservedForce reported in reportedForces.Where(f => f.OwnerPlayerId == viewer.Id && f.Id != movingForce.Id))
            {
                Assert.That(reported.HasCampaignMovementRemaining, Is.False, $"Force {reported.Id} has spent its movement and is reported as such.");
            }

            Assert.That(reportedRivalForce, Is.Not.Null, "The rival Force is standing on the viewer's own tile, so it is in sight.");
            Assert.That(reportedRivalForce!.HasCampaignMovementRemaining, Is.Null,
                "A rival's remaining movement is masked — seeing a Force is not the same as knowing whether it can still act.");

            Assert.That(reportedMovingForce.MovementMode, Is.EqualTo(MovementMode.ForcedMarch), "The viewer is told their own Force's mode.");
            Assert.That(reportedRivalForce.MovementMode, Is.Null, "A rival's mode is never told.");
        }
    }

    [Test, Description("A builder's progress is reported to its owner and masked for a rival's builder in sight, since the rate gives away its strength and movement.")]
    public async Task ReportedForcesCarryOwnBuildingProgressAndMaskARivalsAsync()
    {
        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();

        List<Player> players = await setup.Players.Where(p => p.GameId == gameId).OrderBy(p => p.Id).ToListAsync();
        Player viewer = players[0];
        Player rival = players[1];

        UnitInstance ownBuilder = await setup.UnitInstances.Where(u => u.GameId == gameId && u.PlayerId == viewer.Id).OrderBy(u => u.Id).FirstAsync();
        UnitInstance rivalBuilder = await setup.UnitInstances.Where(u => u.GameId == gameId && u.PlayerId == rival.Id).OrderBy(u => u.Id).FirstAsync();

        var village = new Structure
        {
            Code = "building-progress-village",
            Name = "Village",
            RecordTypeId = (int)RecordType.Structure,
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = 2_800_000,
            SightRange = 1,
            SightDirection = DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = "village.png",
            FullImagePath = "village.png"
        };

        ownBuilder.BuildingStructureInstance = BuildSite(ownBuilder, village);
        rivalBuilder.BuildingStructureInstance = BuildSite(rivalBuilder, village);

        setup.Settlements.AddRange(
            BuildSettlement(ownBuilder, ownBuilder.BuildingStructureInstance, "Riverhold"),
            BuildSettlement(rivalBuilder, rivalBuilder.BuildingStructureInstance, "Rivalhold"));

        // Parked on the viewer's tile so it is certainly in sight, or the masking assertion could pass vacuously.
        setup.Entry(rivalBuilder).Property(f => f.CampaignMapTileId).CurrentValue = ownBuilder.CampaignMapTileId;

        await setup.SaveChangesAsync();

        await SpotAsync(gameId, viewer.Id, rivalBuilder.CommandId);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<ObserverSight>> result =
            await _mediator.Send(new GetPlayerCampaignMapRequest(gameId, viewer.Id));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        List<ObservedForce> reportedForces = [.. result.SuccessValue!.SelectMany(observer => observer.SeenTiles).SelectMany(tile => tile.Forces).DistinctBy(force => force.Id)];

        ForceBuildingProgress? ownBuilding = reportedForces.Single(force => force.Id == ownBuilder.Id).Building;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ownBuilding?.StructureInstanceId, Is.EqualTo(ownBuilder.BuildingStructureInstanceId));
            Assert.That(ownBuilding?.Tier, Is.EqualTo(SettlementTier.Village));
            Assert.That(ownBuilding?.BuildPointsProgress, Is.EqualTo(700));
            Assert.That(ownBuilding?.BuildPointsRequired, Is.EqualTo(2_800));
            Assert.That(reportedForces.Single(force => force.Id == rivalBuilder.Id).Building, Is.Null, "The rival's builder is in sight, but not its progress.");
        }
    }

    private static StructureInstance BuildSite(UnitInstance builder, Structure kind)
    {
        return new StructureInstance
        {
            GameId = builder.GameId,
            CampaignMapTileId = builder.CampaignMapTileId,
            Structure = kind,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = builder.PlayerId,
            CreatedOnTurnId = 1,
            BuildPointsProgress = 700_000,
            BuildPointsPerTurn = 700_000
        };
    }

    private static Settlement BuildSettlement(UnitInstance builder, StructureInstance site, string name)
    {
        return new Settlement
        {
            GameId = builder.GameId,
            StructureInstance = site,
            FoundingPlayerId = builder.PlayerId,
            Name = name,
            Tier = SettlementTier.Village,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        };
    }

    [Test, Description("Every reported unit, the viewer's own and any rival's in sight, is placed on the tile it actually occupies and credited to its real owner.")]
    public async Task ReportedForcesArePlacedOnTheirOwnTileAndOwnerAsync()
    {
        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();

        Player viewer = await setup.Players.Where(p => p.GameId == gameId).OrderBy(p => p.Id).FirstAsync();

        // The whole Force roster, keyed by id, with the coordinates of the tile each one stands on.
        var forcePlacements = await setup.UnitInstances
            .Where(t => t.GameId == gameId)
            .Select(t => new
            {
                t.Id,
                t.PlayerId,
                t.CampaignMap.XCoord,
                t.CampaignMap.YCoord
            })
            .ToDictionaryAsync(t => t.Id);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<ObserverSight>> result =
            await _mediator.Send(new GetPlayerCampaignMapRequest(gameId, viewer.Id, LoadWholeMap: true));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        // Flatten to (Force, the tile it was reported on). The two players start adjacent on this map,
        // so a rival's units may legitimately fall inside the viewer's sight; what matters is that
        // whatever comes back is on the right tile and credited to the right commander.
        var reported = result.SuccessValue!
            .SelectMany(observer => observer.SeenTiles)
            .SelectMany(tile => tile.Forces.Select(force => new { Force = force, tile.XCoord, tile.YCoord }))
            .ToList();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(reported, Is.Not.Empty, "The viewer sees at least their own starting units.");

            foreach (var entry in reported)
            {
                Assert.That(forcePlacements.ContainsKey(entry.Force.Id), Is.True,
                    $"Force {entry.Force.Id} is a real unit in this game.");

                var placement = forcePlacements[entry.Force.Id];

                Assert.That(entry.XCoord, Is.EqualTo(placement.XCoord), $"Force {entry.Force.Id} is reported on its own X coordinate.");
                Assert.That(entry.YCoord, Is.EqualTo(placement.YCoord), $"Force {entry.Force.Id} is reported on its own Y coordinate.");
                Assert.That(entry.Force.OwnerPlayerId, Is.EqualTo(placement.PlayerId), $"Force {entry.Force.Id} is credited to its owner.");
            }
        }
    }

    [Test, Description("A rival's Force standing in plain Sight stays off the map until the viewer has spotted it.")]
    public async Task ShouldHideAnUnspottedRivalInSightAsync()
    {
        int gameId = await SetupSecondGameAsync();
        (Player viewer, List<UnitInstance> rivalForces) = await ParkRivalForcesOnTheViewerAsync(gameId, count: 1);

        List<ObservedForce> reported = await ReportedForcesAsync(gameId, viewer.Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(reported.Select(force => force.Id), Does.Not.Contain(rivalForces[0].Id));
            Assert.That(reported, Is.Not.Empty, "The viewer's own Forces are still reported, spotted or not.");
            Assert.That(reported, Has.All.Property(nameof(ObservedForce.OwnerPlayerId)).EqualTo(viewer.Id));
        }
    }

    [Test, Description("A rival's Force the viewer has spotted is reported where it stands.")]
    public async Task ShouldShowASpottedRivalInSightAsync()
    {
        int gameId = await SetupSecondGameAsync();
        (Player viewer, List<UnitInstance> rivalForces) = await ParkRivalForcesOnTheViewerAsync(gameId, count: 1);

        await SpotAsync(gameId, viewer.Id, rivalForces[0].CommandId);

        List<ObservedForce> reported = await ReportedForcesAsync(gameId, viewer.Id);

        Assert.That(reported.Select(force => force.Id), Does.Contain(rivalForces[0].Id));
    }

    [Test, Description("A rival Command nobody has spotted hides every Unit under it, so no member gives the others away.")]
    public async Task ShouldHideAWholeUnspottedCommandAsync()
    {
        int gameId = await SetupSecondGameAsync();
        (Player viewer, List<UnitInstance> rivalForces) = await ParkRivalForcesOnTheViewerAsync(gameId, count: 2);

        await PutUnderACommandAsync(rivalForces);

        List<ObservedForce> reported = await ReportedForcesAsync(gameId, viewer.Id);

        Assert.That(reported.Select(force => force.Id), Has.None.AnyOf(rivalForces.Select(force => force.Id).ToArray()));
    }

    [Test, Description("A spotted rival Command shows every Unit under it, because what is spotted is the Command as one Force.")]
    public async Task ShouldShowAWholeSpottedCommandAsync()
    {
        int gameId = await SetupSecondGameAsync();
        (Player viewer, List<UnitInstance> rivalForces) = await ParkRivalForcesOnTheViewerAsync(gameId, count: 2);

        int commandId = await PutUnderACommandAsync(rivalForces);
        await SpotAsync(gameId, viewer.Id, commandId);

        List<ObservedForce> reported = await ReportedForcesAsync(gameId, viewer.Id);

        Assert.That(
            reported.Where(force => force.CommandId == commandId).Select(force => force.Id),
            Is.EquivalentTo(rivalForces.Select(force => force.Id)),
            "Each names its Command, which is what the client groups them by.");
    }

    [Test, Description("A Player's own name for a Command is sent to them alone: anyone else gets the owner's faction, and not even that before they have met.")]
    public async Task ShouldSendACommandsOwnNameOnlyToItsOwnerAsync([Values] bool hasMet, [Values(1, 2)] int unitCount)
    {
        int gameId = await SetupSecondGameAsync();
        (Player viewer, List<UnitInstance> rivalForces) = await ParkRivalForcesOnTheViewerAsync(gameId, unitCount);
        int commandId = await PutUnderACommandAsync(rivalForces);
        await SpotAsync(gameId, viewer.Id, commandId);

        int rivalId = rivalForces[0].PlayerId;
        string rivalFaction;

        await using (AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync())
        {
            rivalFaction = await setup.Players.Where(player => player.Id == rivalId).Select(player => player.FactionName).SingleAsync();
            await setup.Commands.Where(command => command.Id == commandId).ExecuteUpdateAsync(set => set.SetProperty(command => command.Name, "Ironsides"));
            await setup.PlayerRelationships
                .Where(relationship => relationship.PlayerId == viewer.Id && relationship.OtherPlayerId == rivalId)
                .ExecuteUpdateAsync(set => set.SetProperty(relationship => relationship.FirstContactRound, hasMet ? 1 : null));
        }

        IEnumerable<string> namesSentToRival = (await ReportedForcesAsync(gameId, rivalId)).Where(force => force.CommandId == commandId).Select(force => force.ForceName);
        IEnumerable<string> namesSentToViewer = (await ReportedForcesAsync(gameId, viewer.Id)).Where(force => force.CommandId == commandId).Select(force => force.ForceName);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(namesSentToRival, Is.EqualTo(Enumerable.Repeat("Ironsides", unitCount)));
            Assert.That(namesSentToViewer, Is.EqualTo(Enumerable.Repeat(hasMet ? $"{rivalFaction} Force" : "Unknown Force", unitCount)));
        }
    }

    /// <summary>
    /// Moves the rival's first Forces onto the viewer's first Force's tile, so they are certainly in Sight and any absence is the spotting rule at work.
    /// </summary>
    private async Task<(Player Viewer, List<UnitInstance> RivalForces)> ParkRivalForcesOnTheViewerAsync(int gameId, int count)
    {
        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();

        List<Player> players = await setup.Players.Where(p => p.GameId == gameId).OrderBy(p => p.Id).ToListAsync();
        UnitInstance viewerForce = await setup.UnitInstances.Where(u => u.GameId == gameId && u.PlayerId == players[0].Id).OrderBy(u => u.Id).FirstAsync();
        List<UnitInstance> rivalForces = await setup.UnitInstances.Where(u => u.GameId == gameId && u.PlayerId == players[1].Id).OrderBy(u => u.Id).Take(count).ToListAsync();

        Assert.That(rivalForces, Has.Count.EqualTo(count), "Game setup spawns enough rival Forces for the test.");

        foreach (UnitInstance rivalForce in rivalForces)
        {
            setup.Entry(rivalForce).Property(f => f.CampaignMapTileId).CurrentValue = viewerForce.CampaignMapTileId;
        }

        await setup.SaveChangesAsync();

        return (players[0], rivalForces);
    }

    private async Task<int> PutUnderACommandAsync(List<UnitInstance> forces)
    {
        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();

        var command = new Command { GameId = forces[0].GameId, OwnerPlayerId = forces[0].PlayerId, CampaignMapTileId = forces[0].CampaignMapTileId };
        setup.Commands.Add(command);
        await setup.SaveChangesAsync();

        int[] forceIds = [.. forces.Select(force => force.Id)];
        await setup.UnitInstances.Where(u => forceIds.Contains(u.Id)).ExecuteUpdateAsync(setters => setters.SetProperty(u => u.CommandId, command.Id));

        return command.Id;
    }

    private async Task SpotAsync(int gameId, int playerId, int commandId)
    {
        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();

        setup.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = gameId, PlayerId = playerId, CommandId = commandId, SpottedAtRound = 1 });

        await setup.SaveChangesAsync();
    }

    private async Task<List<ObservedForce>> ReportedForcesAsync(int gameId, int playerId)
    {
        ServiceResultBase.ServiceResult<IReadOnlyCollection<ObserverSight>> result = await _mediator.Send(new GetPlayerCampaignMapRequest(gameId, playerId, LoadWholeMap: true));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return [.. result.SuccessValue!.SelectMany(observer => observer.SeenTiles).SelectMany(tile => tile.Forces).DistinctBy(force => force.Id)];
    }

    [Test, Description("Game context carries the game's own map offset and dimensions, rather than the shared gallery row's.")]
    public async Task GameContextCarriesTheGamesOwnMapOffsetAndDimensionsAsync()
    {
        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext setup = await DbFactory.CreateDbContextAsync();

        GameIndex game = await setup.GameIndex.SingleAsync(g => g.Id == gameId);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<GameContext>> result =
            await _mediator.Send(new GetGameContextRequest(gameId, null));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        GameContext gameContext = result.SuccessValue!.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(gameContext.CampaignMapOffsetId, Is.EqualTo(game.CampaignMapOffsetId));
            Assert.That(gameContext.MapWidth, Is.EqualTo(_MAP_WIDTH));
            Assert.That(gameContext.MapHeight, Is.EqualTo(_MAP_HEIGHT));
        }
    }
}
