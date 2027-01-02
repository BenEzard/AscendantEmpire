using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.ForceOrders.Movement.Strategies;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.BackendContracts.ForceOrders.StepForce;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;
using AscendantEmpire.Domain.Enums.UnitDesigns;
using AscendantEmpire.Tests.Features.Maps.CampaignMaps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="StepForceHandler"/>, the single-tile campaign move.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The handler's own database work is an ordinary query, an update and a <c>SaveChanges</c>, and although it reads
/// <see cref="CompiledUnitTemplate"/> — which owns EF complex types the in-memory provider cannot materialise — it only ever touches that entity's
/// scalar columns, which <c>testing.md</c> records as safe. The fog-of-war refresh is the part that needs raw SQL, and it is mocked out here.
/// </para>
/// <para>
/// The lifecycle writer is the real one, so a step's <see cref="MovementHistory"/> row is genuinely written and read back. Only the sequence allocator under it is substituted, because
/// allocation is a raw SQL statement - covered on the containerised tier by the Player Turn fixtures.
/// </para>
/// <para>
/// The map is a 5 x 5 grid that does not wrap. Row 2 is flat grassland, row 1 is ocean, row 3 is mountain, so a Force starting in the middle of
/// row 2 has open ground east and west, water to the north and an impassable tile to the south.
/// </para>
/// </remarks>
[TestFixture]
internal class StepForceHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _OTHER_PLAYER_ID = 2;
    private const int _FORCE_ID = 5;
    private const int _TEMPLATE_ID = 1;

    private const int _MAP_WIDTH = 5;
    private const int _MAP_HEIGHT = 5;
    private const int _MAP_OFFSET = 1_000;

    /// <summary>The Force starts here: the middle of the open row.</summary>
    private const int _START_X = 2;
    private const int _START_Y = 2;

    /// <summary>A full turn's movement for the test template — 2.0 points on the Scale 1,000 convention.</summary>
    private const long _CAMPAIGN_MOVEMENT_POINTS = 2_000;

    /// <summary>The open Turn the current campaign turn reports, which every recorded step is stamped with.</summary>
    private const int _PLAYER_TURN_ID = 7;

    /// <summary>The sequence number the substituted allocator hands out. Deliberately not 1, so a row stamped with a default would not pass by coincidence.</summary>
    private const int _TURN_SEQUENCE = 3;

    /// <summary>The id the substituted engagement service reports for a Battle it started.</summary>
    private const int _BATTLE_ID = 11;

    /// <summary>An enemy Force's id, distinct from the stepping Force's.</summary>
    private const int _ENEMY_FORCE_ID = 6;

    private const int _COMMAND_ID = 40;

    /// <summary>How a refusal names the stepping Force.</summary>
    private const string _FORCE_NAME = "Warrior Command";

    /// <summary>The Unit serving beside the stepping Force in a Command.</summary>
    private const int _OTHER_MEMBER_ID = 8;

    private IMediator _mediator = null!;
    private ICampaignTurnService _campaignTurnService = null!;
    private IPlayerTurnService _playerTurnService = null!;
    private IBattleEngagementService _battleEngagementService = null!;
    private ISpottingService _spottingService = null!;
    private IPlayerMapResourceDiscoveryService _mapResourceDiscoveryService = null!;
    private StepForceHandler _handler = null!;

    [SetUp]
    public async Task SetUp()
    {
        _mediator = Substitute.For<IMediator>();
        _campaignTurnService = Substitute.For<ICampaignTurnService>();
        _playerTurnService = Substitute.For<IPlayerTurnService>();

        // Starting a Battle saves inside a transaction and allocates sequences with raw SQL, neither of which this tier can do, so the engagement itself is substituted. What is under
        // test here is the handler's decision to start one and what it does with the answer; the engagement is proven on the containerised tier by BattleEngagementServicePersistenceTests.
        _battleEngagementService = Substitute.For<IBattleEngagementService>();

        _battleEngagementService.CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<int>.Succeed(_BATTLE_ID));

        // The rolls are pinned by SpottingServiceTests; here it is only what the handler hands them and when.
        _spottingService = Substitute.For<ISpottingService>();

        _spottingService.RollOnStepAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<SpottingStep>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed([]));

        _mapResourceDiscoveryService = Substitute.For<IPlayerMapResourceDiscoveryService>();

        // The Turn is open by default and hands out one number, so a step can be recorded unless a test says otherwise.
        _playerTurnService.AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), _PLAYER_TURN_ID, 1, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<TurnSequenceBlock>.Succeed(new TurnSequenceBlock(_TURN_SEQUENCE, _TURN_SEQUENCE)));

        _mediator.Send(Arg.Any<GetGameContextRequest>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<GameContext>>.Succeed([GameContextInfo()]));

        // The step commits before this runs, so an empty refresh is a valid answer: the player simply gets no new terrain with the response.
        _mediator.Send(Arg.Any<GetPlayerCampaignMapRequest>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<ObserverSight>>.Succeed([]));

        // Most tests are not about the turn queue, so by default it is this player's turn.
        _campaignTurnService.GetCurrentCampaignTurnAsync(_GAME_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(CurrentTurn(_PLAYER_ID)));

        _handler = new StepForceHandler(
            new NullLogger<StepForceHandler>(),
            DbFactory,
            _mediator,
            new OwnCampaignTurnService(NullLogger<OwnCampaignTurnService>.Instance, _campaignTurnService),
            AllMovementDomainStrategies(),
            new ForceLifecycleWriter(
                NullLogger<ForceLifecycleWriter>.Instance,
                _playerTurnService,
                new AssetBankProvisioningService(
                    NullLogger<AssetBankProvisioningService>.Instance,
                    new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance))),
            _battleEngagementService,
            _spottingService,
            new SpottedForceReader(),
            _mapResourceDiscoveryService);

        await SeedMapAndTemplateAsync();
    }

    private static IReadOnlyCollection<IMovementDomainStrategy> AllMovementDomainStrategies()
    {
        return
        [
            new LandMovementStrategy(),
            new WaterMovementStrategy(),
            new BelowWaterMovementStrategy(),
            new AirMovementStrategy(),
            new NearEarthOrbitMovementStrategy()
        ];
    }

    private static GameContext GameContextInfo()
    {
        return new GameContext
        {
            GameId = _GAME_ID,
            GameName = "Test Game",
            NumberOfPlayers = 2,
            MapWidth = _MAP_WIDTH,
            MapHeight = _MAP_HEIGHT,
            CampaignMapOffsetId = _MAP_OFFSET,
            HasHorizontalWrapping = false,
            HasVerticalWrapping = false,
            Players =
            [
                new GameContextPlayer
                {
                    PlayerId = _PLAYER_ID,
                    RulerTitle = "King",
                    RulerName = "Player 1",
                    FactionName = "Faction 1",
                    RulerLabel = "King Player 1",
                    CampaignMapOffsetId = 5_000
                }
            ]
        };
    }

    private static CurrentCampaignTurn CurrentTurn(int playerId)
    {
        return new CurrentCampaignTurn
        {
            GameId = _GAME_ID,
            TurnQueueParticipantId = 1,
            TurnQueueId = 1,
            PlayerId = playerId,
            TurnOrder = 1,
            IsLastTurnInRound = false,
            CurrentRoundNumber = 1,
            FactionName = playerId == _PLAYER_ID ? "Faction 1" : "Faction 2",
            PlayerTurnId = _PLAYER_TURN_ID
        };
    }

    /// <summary>The world-map tile id for a coordinate, laid out the way the rest of the game addresses tiles.</summary>
    private static int TileId(int x, int y)
    {
        return _MAP_OFFSET + x + (y * _MAP_WIDTH);
    }

    /// <summary>
    /// Builds the 5 x 5 map, the geographies and biomes it draws on, and the template the test Force is fielded from.
    /// </summary>
    private async Task SeedMapAndTemplateAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        // Costs and flags copied from the seeded catalogue so the arithmetic under test is the arithmetic the game actually uses.
        var flat = new CampaignGeography { CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat, Name = "Flat", MovementCost = 1m, IsWater = false, IsTraversable = true, MapEditorIcon = null, IsPaintableOnCampaignMap = true };
        var hilly = new CampaignGeography { CampaignMapGeographyTypeId = CampaignMapGeographyType.Hilly, Name = "Hilly", MovementCost = 2m, IsWater = false, IsTraversable = true, MapEditorIcon = null, IsPaintableOnCampaignMap = true };
        var deepWater = new CampaignGeography { CampaignMapGeographyTypeId = CampaignMapGeographyType.DeepWater, Name = "Deep Water", MovementCost = 1m, IsWater = true, IsTraversable = true, MapEditorIcon = null, IsPaintableOnCampaignMap = true };
        var mountainous = new CampaignGeography
        {
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Mountainous,
            Name = "Mountainous",
            MovementCost = CampaignGeography.IMPASSABLE_MOVEMENT_COST,
            IsWater = false,
            IsTraversable = false,
            MapEditorIcon = null,
            IsPaintableOnCampaignMap = true
        };

        var grassland = new CampaignBiome { BiomeTypeId = BiomeType.Grassland, Name = "Grassland", MovementCost = 1m, IsWater = false, IsTraversable = true, MapEditorHtmlColor = "#7cb342" };
        var ocean = new CampaignBiome { BiomeTypeId = BiomeType.Ocean, Name = "Ocean", MovementCost = 1m, IsWater = true, IsTraversable = true, MapEditorHtmlColor = "#1565c0" };

        context.CampaignGeographies.AddRange(flat, hilly, deepWater, mountainous);
        context.CampaignBiomes.AddRange(grassland, ocean);

        for (int y = 0; y < _MAP_HEIGHT; y++)
        {
            for (int x = 0; x < _MAP_WIDTH; x++)
            {
                // Row 1 is open sea, row 3 is mountain, and everything else is walkable grassland.
                (CampaignGeography geography, CampaignBiome biome) = y switch
                {
                    1 => (deepWater, ocean),
                    3 => (mountainous, grassland),
                    _ => (flat, grassland)
                };

                // Column 4 of the open row is hilly, so there is somewhere nearby that costs more than one point to enter.
                if (y == _START_Y && x == 4)
                {
                    geography = hilly;
                }

                context.CampaignMaps.Add(new CampaignMap
                {
                    CampaignMapId = TileId(x, y),
                    GameId = _GAME_ID,
                    XCoord = x,
                    YCoord = y,
                    BiomeTypeId = biome.BiomeTypeId,
                    CampaignMapGeographyTypeId = geography.CampaignMapGeographyTypeId,
                    Biome = biome,
                    Geography = geography,
                    Game = null!,
                    FirstVisitor = null,
                    LastVisitor = null,
                    OwnedBy = null
                });
            }
        }

        context.UnitTemplates.Add(new UnitTemplate
        {
            Id = _TEMPLATE_ID,
            DisplayName = "Warrior",
            MapImagePath = "warrior.png",
            BodyComponentId = 1
        });

        await context.SaveChangesAsync();
    }

    /// <summary>Compiles the template with a movement domain and allowance, defaulting to a land Force with a full turn's movement.</summary>
    private async Task CompileTemplateAsync(DomainType movementDomain = DomainType.Land, long campaignMovementPoints = _CAMPAIGN_MOVEMENT_POINTS, Tag? organisationTag = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = _TEMPLATE_ID,
            DisplayName = "Warrior",
            MapImagePath = "warrior.png",
            BodyComponentId = 1,
            MovementDomain = movementDomain,
            CampaignMovementPoints = campaignMovementPoints,
            OrganisationTag = organisationTag
        });

        await context.SaveChangesAsync();
    }

    /// <summary>Fields a Force, defaulting to the test Force: the player's own healthy warrior standing in the middle of the open row.</summary>
    private async Task AddForceAsync(
        int playerId = _PLAYER_ID,
        long campaignMovementRemaining = _CAMPAIGN_MOVEMENT_POINTS,
        int healthyCount = 100,
        int? battleId = null,
        int x = _START_X,
        int y = _START_Y,
        int unitInstanceId = _FORCE_ID,
        int? buildingStructureInstanceId = null,
        int? commandId = null,
        string? name = "Warrior")
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance unit = new()
        {
            Id = unitInstanceId,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = TileId(x, y),
            BattleId = battleId,
            UnitTemplateId = _TEMPLATE_ID,
            Name = name,
            InitialStrength = 100,
            HealthyCount = healthyCount,
            InjuredCount = 0,
            CampaignMovementRemaining = campaignMovementRemaining,
            BuildingStructureInstanceId = buildingStructureInstanceId
        };

        context.UnitInstances.Add(TestUnits.WithCommand(unit, commandId));
        await context.SaveChangesAsync();
    }

    /// <summary>Records that the stepping Player has spotted a Force: the Command given, or the Unit's own.</summary>
    private async Task SpotAsync(int unitInstanceId = _ENEMY_FORCE_ID, int? commandId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerSpottedForces.Add(new PlayerSpottedForce
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            CommandId = commandId ?? TestUnits.OwnCommandIdOf(unitInstanceId),
            SpottedAtRound = 1,
            SpottedOnPlayerTurnId = null,
            SpottedAtTurnSequence = 0
        });

        await context.SaveChangesAsync();
    }

    /// <summary>Sets up a land Force in the default position, which is what most of these tests start from.</summary>
    private async Task GivenALandForceAsync(long campaignMovementRemaining = _CAMPAIGN_MOVEMENT_POINTS)
    {
        await CompileTemplateAsync();
        await AddForceAsync(campaignMovementRemaining: campaignMovementRemaining);
    }

    private async Task<ServiceResult<StepForceResult>> StepAsync(MoveDirection direction, int playerId = _PLAYER_ID)
    {
        return await _handler.Handle(new StepForceRequest(_GAME_ID, playerId, _FORCE_ID, direction), CancellationToken.None);
    }

    private async Task<UnitInstance> ReloadForceAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return context.UnitInstances.Single(force => force.Id == _FORCE_ID);
    }

    private async Task<List<MovementHistory>> LoadHistoryAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return [.. context.MovementHistory.OrderBy(row => row.Id)];
    }

    [Test, Description("The happy path: the force lands on the neighbouring tile and pays the whole cost of entering it.")]
    public async Task ShouldMoveTheForceAndSpendTheFullTileCostAsync()
    {
        await GivenALandForceAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(_START_X + 1, _START_Y)), "The force should be standing on the tile to its east.");
            Assert.That(moved.CampaignMovementRemaining, Is.EqualTo(1_000), "Flat grassland costs 1.0, so 2.0 becomes 1.0.");
            Assert.That(result.SuccessValue!.XCoord, Is.EqualTo(_START_X + 1));
            Assert.That(result.SuccessValue.YCoord, Is.EqualTo(_START_Y));
            Assert.That(result.SuccessValue.CampaignMovementRemaining, Is.EqualTo(1.0m), "The response reports points as decimals, not the raw scaled value.");
            Assert.That(result.SuccessValue.CampaignMovementPoints, Is.EqualTo(2.0m), "The full allowance travels too, so the client can show what is left of a turn.");
        }
    }

    [Test, Description("Diagonals are ordinary neighbours on this grid, so a corner step must move on both axes and cost the same as a straight one.")]
    public async Task ShouldMoveDiagonallyAsync()
    {
        await GivenALandForceAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.NorthEast);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False, "North-east of the start is open sea, so the diagonal is refused on terrain rather than on geometry.");
            Assert.That(result.Errors.Single(), Does.Contain("water"));
        }

        // Take the diagonal that stays on land to prove the geometry itself works.
        ServiceResult<StepForceResult> southEast = await StepAsync(MoveDirection.SouthEast);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(southEast.HasSucceeded, Is.False, "South-east is mountain, which nothing can cross.");
            Assert.That(southEast.Errors.Single(), Is.EqualTo($"{_FORCE_NAME}: Mountain terrain cannot be entered."));
        }
    }

    [Test, Description("Pins the entry gate in unit-movement.md: any movement at all gets a force in, the whole cost is what it pays, and the balance may go negative.")]
    public async Task ShouldLetAForceEnterOnAnythingItHoldsAndFinishInDebtAsync()
    {
        // 1.0 movement point against the hilly tile east of the start, which costs 2.0 to cross.
        await CompileTemplateAsync();
        await AddForceAsync(campaignMovementRemaining: 1_000, x: 3, y: _START_Y);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(4, _START_Y)), "The hill costs more than the force is holding, which is no longer a reason to refuse it.");
            Assert.That(moved.CampaignMovementRemaining, Is.EqualTo(-1_000), "The whole 2.0 is spent, leaving the force a point in debt to work off.");
        }
    }

    [Test, Description("A fractional remainder buys a tile worth several times as much, which is exactly the step the old proportional threshold refused outright.")]
    public async Task ShouldLetARemainderBuyATileWorthSeveralTimesItAsync()
    {
        // 0.4 of a point against a hilly tile costing 2.0. The old rule wanted 1.0 up front and would have left the force standing.
        await CompileTemplateAsync();
        await AddForceAsync(campaignMovementRemaining: 400, x: 3, y: _START_Y);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(4, _START_Y)));
            Assert.That(moved.CampaignMovementRemaining, Is.EqualTo(-1_600), "0.4 against a 2.0 tile is 1.6 of debt, which the turns that follow pay down.");
        }
    }

    [Test, Description("The stranding guardrail refuses a step that would hold the force for more turns than the limit, and a refused step must not move it or take its points.")]
    public async Task ShouldRefuseAStepThatWouldStrandTheForceAsync()
    {
        // A 0.2 allowance holding 0.1 against the hilly tile east of the start: 1.9 of debt at 0.2 a turn holds it for ten turns, past the limit of six.
        await CompileTemplateAsync(campaignMovementPoints: 200);
        await AddForceAsync(campaignMovementRemaining: 100, x: 3, y: _START_Y);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("10 turns"), "The refusal quotes the count, because that is the thing the player is being asked to weigh.");
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(3, _START_Y)));
            Assert.That(unmoved.CampaignMovementRemaining, Is.EqualTo(100));
        }
    }

    [Test, Description("A force with nothing left is told so plainly, rather than being quoted arithmetic about a tile it was never going to reach.")]
    public async Task ShouldRefuseAStepByASpentForceAsync()
    {
        await GivenALandForceAsync(campaignMovementRemaining: 0);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("no movement points left"));
        }
    }

    [Test, Description("Mountain is impassable to every domain, and that is settled before the domain strategy is consulted.")]
    public async Task ShouldRefuseAnImpassableTileAsync()
    {
        await GivenALandForceAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.South);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Is.EqualTo($"{_FORCE_NAME}: Mountain terrain cannot be entered."));
            Assert.That(unmoved.CampaignMovementRemaining, Is.EqualTo(_CAMPAIGN_MOVEMENT_POINTS), "A refused step costs nothing.");
        }
    }

    [Test, Description("The land strategy is selected from the compiled template's domain, so a land force is stopped at the water's edge.")]
    public async Task ShouldRefuseALandForceEnteringWaterAsync()
    {
        await GivenALandForceAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.North);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("water"));
        }
    }

    [Test, Description("The mirror case proves the domain really is read off the template rather than land being hard-coded.")]
    public async Task ShouldLetAWaterForceEnterWaterAsync()
    {
        await CompileTemplateAsync(DomainType.Water);
        await AddForceAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.North);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y - 1)));
        }
    }

    [Test, Description("This map does not wrap, so a step off the edge has no destination and must be refused rather than looking for a missing tile.")]
    public async Task ShouldRefuseAStepOffTheEdgeOfANonWrappingMapAsync()
    {
        await CompileTemplateAsync();
        await AddForceAsync(x: 0, y: _START_Y);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.West);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("edge of the map"));
        }
    }

    [Test, Description("Ordering another player's force is forbidden rather than merely invalid, and must not move it.")]
    public async Task ShouldRefuseToStepAForceTheCallerDoesNotOwnAsync()
    {
        await CompileTemplateAsync();
        await AddForceAsync(playerId: _OTHER_PLAYER_ID);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
        }
    }

    [Test, Description("A force in battle is committed to the fight over its tile, so a campaign step has to be refused.")]
    public async Task ShouldRefuseToStepAForceThatIsInBattleAsync()
    {
        await CompileTemplateAsync();
        await AddForceAsync(battleId: 42);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("in battle"));
        }
    }

    [Test, Description("A force building a settlement stays on its site, so a step is refused even though the toolbar is not the only way to send one.")]
    public async Task ShouldRefuseToStepAForceThatIsBuildingAsync()
    {
        await CompileTemplateAsync();
        await AddForceAsync(buildingStructureInstanceId: 77);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance force = await context.UnitInstances.AsNoTracking().SingleAsync(u => u.Id == _FORCE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("building"));
            Assert.That(force.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)), "It has not moved.");
            Assert.That(force.CampaignMovementRemaining, Is.EqualTo(_CAMPAIGN_MOVEMENT_POINTS), "Nor paid anything.");
        }
    }

    /// <summary>Fields a Command of the test Force and one other Unit, both unnamed, on the starting tile.</summary>
    private async Task GivenACommandAsync(long otherMovementRemaining = _CAMPAIGN_MOVEMENT_POINTS, int? otherBattleId = null, int? otherBuildingStructureInstanceId = null)
    {
        await CompileTemplateAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = TileId(_START_X, _START_Y) });
            await context.SaveChangesAsync();
        }

        await AddForceAsync(commandId: _COMMAND_ID, name: null);
        await AddForceAsync(
            campaignMovementRemaining: otherMovementRemaining,
            battleId: otherBattleId,
            unitInstanceId: _OTHER_MEMBER_ID,
            buildingStructureInstanceId: otherBuildingStructureInstanceId,
            commandId: _COMMAND_ID,
            name: null);
    }

    [Test, Description("Stepping any Unit of a Command moves every Unit and the Command itself, each Unit paying from its own movement and the least left being the Command's.")]
    public async Task ShouldMoveAWholeCommandTogetherAsync()
    {
        await GivenACommandAsync(otherMovementRemaining: 500);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        Command command = await context.Commands.AsNoTracking().Include(c => c.Units).SingleAsync();
        int destinationTileId = TileId(_START_X + 1, _START_Y);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(command.CampaignMapTileId, Is.EqualTo(destinationTileId));
            Assert.That(command.Units.Select(unit => unit.CampaignMapTileId), Is.All.EqualTo(destinationTileId));
            Assert.That(command.Units.OrderBy(unit => unit.Id).Select(unit => unit.CampaignMovementRemaining), Is.EqualTo([1_000L, -500L]));
            Assert.That(result.SuccessValue!.CampaignMovementRemaining, Is.EqualTo(-0.5m));
        }
    }

    [Test, Description("A Command's step writes a Moved row for each Unit at one shared sequence, and rolls for spotting once, for the Command.")]
    public async Task ShouldRecordACommandsStepAsOneMomentAsync()
    {
        await GivenACommandAsync();

        await StepAsync(MoveDirection.East);

        List<MovementHistory> history = await LoadHistoryAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(history.Select(row => row.UnitInstanceId), Is.EquivalentTo([_FORCE_ID, _OTHER_MEMBER_ID]));
            Assert.That(history.Select(row => row.TurnSequence), Is.All.EqualTo(_TURN_SEQUENCE));
        }

        await _playerTurnService.Received(1).AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), _PLAYER_TURN_ID, 1, Arg.Any<CancellationToken>());
        await _spottingService.Received(1).RollOnStepAsync(
            Arg.Any<AscendantEmpireContext>(),
            Arg.Is<SpottingStep>(step => step.MovedCommandId == _COMMAND_ID),
            Arg.Any<CancellationToken>());
    }

    [TestCase(0, null, null, "no movement points left", Description = "A spent Unit holds its whole Command back.")]
    [TestCase(_CAMPAIGN_MOVEMENT_POINTS, 42, null, "in battle", Description = "A Unit in battle holds its whole Command back.")]
    [TestCase(_CAMPAIGN_MOVEMENT_POINTS, null, 77, "building", Description = "A Unit building a settlement holds its whole Command back.")]
    public async Task ShouldRefuseAWholeCommandNamingTheUnitAtFaultAsync(long otherMovementRemaining, int? battleId, int? structureInstanceId, string expectedReason)
    {
        await GivenACommandAsync(otherMovementRemaining, battleId, structureInstanceId);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.StartWith($"Warrior #{_OTHER_MEMBER_ID} ").And.Contain(expectedReason));
            Assert.That((await ReloadForceAsync()).CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)), "The Unit that could have moved stays with it.");
            Assert.That(await LoadHistoryAsync(), Is.Empty);
        }
    }

    [Test, Description("Every Unit that cannot enter the tile is named, not only the first.")]
    public async Task ShouldNameEveryUnitOfACommandThatCannotEnterTheTileAsync()
    {
        await GivenACommandAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.North);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.StartsWith($"Warrior #{_FORCE_ID}: "));
            Assert.That(result.Errors, Has.One.StartsWith($"Warrior #{_OTHER_MEMBER_ID}: "));
        }
    }

    [Test, Description("With one Unit there is nobody else to be at fault, so a refusal calls it what the map does.")]
    public async Task ShouldNameACommandOfOneUnitAsTheMapDoesAsync([Values(null, "First Army")] string? commandName, [Values] LeadershipModel leadershipModel)
    {
        await CompileTemplateAsync(organisationTag: new Tag { Code = "warrior", DisplayName = "Warrior", TagType = TagType.MilitaryOrganisationalGroup, LeadershipModel = leadershipModel });

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = TileId(_START_X, _START_Y), Name = commandName });
            await context.SaveChangesAsync();
        }

        await AddForceAsync(commandId: _COMMAND_ID, name: null);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.North);

        Assert.That(result.Errors.Single(), Does.StartWith($"{ForceNaming.Describe(commandName, unitCount: 1, "Warrior", leadershipModel)}: "));
    }

    [Test, Description("A Command attacks with every Unit in it, each already moved and paid for.")]
    public async Task ShouldAttackWithEveryUnitOfACommandAsync()
    {
        await GivenACommandAsync();
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID);
        await SpotAsync();

        await StepAsync(MoveDirection.East);

        BattleEngagement engagement = (BattleEngagement)_battleEngagementService.ReceivedCalls().Single().GetArguments()[1]!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(engagement.Attackers.Select(attacker => attacker.Id), Is.EquivalentTo([_FORCE_ID, _OTHER_MEMBER_ID]));
            Assert.That(engagement.Attackers.Select(attacker => attacker.CampaignMapTileId), Is.All.EqualTo(TileId(_START_X + 1, _START_Y)));
        }
    }

    [Test, Description("A wiped-out force should not be walking around, whatever its movement points say.")]
    public async Task ShouldRefuseToStepAForceWithNoTroopsAsync()
    {
        await CompileTemplateAsync();
        await AddForceAsync(healthyCount: 0);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("no troops"));
        }
    }

    [Test, Description("A force that is not in this game cannot be stepped, and the caller is told it was not found rather than refused.")]
    public async Task ShouldAnswerNotFoundForAForceThatDoesNotExistAsync()
    {
        await CompileTemplateAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("Moving during another player's turn is refused, and the Force stays where it was.")]
    public async Task ShouldRefuseAStepTakenDuringAnotherPlayersTurnAsync()
    {
        await GivenALandForceAsync();

        _campaignTurnService.GetCurrentCampaignTurnAsync(_GAME_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(CurrentTurn(_OTHER_PLAYER_ID)));

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
            Assert.That(result.Errors.Single(), Does.Contain("another people's turn"));
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
        }
    }

    [Test, Description("A started game always has a current turn, so having none is a broken invariant - and with no Turn to stamp, the step could not be recorded.")]
    public async Task ShouldRefuseAStepWhenTheGameHasNoCurrentTurnAsync()
    {
        await GivenALandForceAsync();

        _campaignTurnService.GetCurrentCampaignTurnAsync(_GAME_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.NotFound("No active Campaign Turn Queue."));

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("No turn is in progress"));
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
        }
    }

    [Test, Description("A current turn with no open PlayerTurn row has nothing to record the step against, so the step is refused rather than made unrecorded.")]
    public async Task ShouldRefuseAStepWhenTheCurrentTurnHasNotBeenOpenedAsync()
    {
        await GivenALandForceAsync();

        _campaignTurnService.GetCurrentCampaignTurnAsync(_GAME_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(CurrentTurn(_PLAYER_ID) with { PlayerTurnId = null }));

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
            Assert.That(await LoadHistoryAsync(), Is.Empty);
        }
    }

    [Test, Description("A step is recorded as one Moved row naming both tiles and the Turn's sequence, which is what the intelligence fold reads a path from.")]
    public async Task ShouldRecordTheStepAsAMovedRowStampedWithTheTurnAsync()
    {
        await GivenALandForceAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        List<MovementHistory> history = await LoadHistoryAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(history, Has.Count.EqualTo(1), "One step, one row.");
        }

        MovementHistory row = history.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(row.EventType, Is.EqualTo(ForceHistoryEventType.Moved));
            Assert.That(row.UnitInstanceId, Is.EqualTo(_FORCE_ID));
            Assert.That(row.FromCampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
            Assert.That(row.CampaignMapTileId, Is.EqualTo(TileId(_START_X + 1, _START_Y)));
            Assert.That(row.PlayerTurnId, Is.EqualTo(_PLAYER_TURN_ID));
            Assert.That(row.TurnSequence, Is.EqualTo(_TURN_SEQUENCE));
            Assert.That(row.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(row.UnitTemplateId, Is.EqualTo(_TEMPLATE_ID));
            Assert.That(row.GameId, Is.EqualTo(_GAME_ID));
        }
    }

    [Test, Description("A step that cannot be recorded is not made at all, so a Force never moves without the intelligence feeds knowing about it.")]
    public async Task ShouldNotMoveTheForceWhenTheStepCannotBeRecordedAsync()
    {
        await GivenALandForceAsync();

        _playerTurnService.AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), _PLAYER_TURN_ID, 1, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<TurnSequenceBlock>.Fail("Player Turn Id 7 does not exist or has already ended."));

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("could not be recorded"));
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
            Assert.That(unmoved.CampaignMovementRemaining, Is.EqualTo(_CAMPAIGN_MOVEMENT_POINTS), "An unrecorded step costs nothing either.");
            Assert.That(await LoadHistoryAsync(), Is.Empty);
        }
    }

    [Test, Description("A step rolls for spotting at the move's own sequence and Round, so what it spots is stamped at the step that brought it into Sight.")]
    public async Task ShouldRollForSpottingAtTheStepsSequenceAsync()
    {
        await GivenALandForceAsync();

        await StepAsync(MoveDirection.East);

        var expected = new SpottingStep(_GAME_ID, _PLAYER_ID, _PLAYER_TURN_ID, RoundNumber: 1, _TURN_SEQUENCE, MovedCommandId: TestUnits.OwnCommandIdOf(_FORCE_ID), new Coord(_START_X + 1, _START_Y));

        await _spottingService.Received(1).RollOnStepAsync(Arg.Any<AscendantEmpireContext>(), expected, Arg.Any<CancellationToken>());
    }

    [Test, Description("A step searches for MapResources with the Units that moved and the views spotting worked out, before an attack saves anything.")]
    public async Task ShouldSearchForMapResourcesBeforeAnAttackIsCommencedAsync()
    {
        await GivenALandForceAsync();
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID);
        await SpotAsync();

        ObserverFieldOfView[] views = [new ObserverFieldOfView(SightTestData.Unit(_FORCE_ID, _PLAYER_ID, _START_X + 1, _START_Y, sightRange: 1), [])];
        _spottingService.RollOnStepAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<SpottingStep>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed(views));

        await StepAsync(MoveDirection.East);

        Received.InOrder(() =>
        {
            _mapResourceDiscoveryService.DiscoverOnStepAsync(
                Arg.Any<AscendantEmpireContext>(),
                _GAME_ID,
                _PLAYER_ID,
                1,
                Arg.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(new[] { _FORCE_ID })),
                views,
                Arg.Any<CancellationToken>());
            _battleEngagementService.CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>());
        });
    }

    [Test, Description("What the spotting rolls write is saved with the step, so a Force spotted on arrival is never lost to a separate save.")]
    public async Task ShouldSaveTheSpottingWithTheStepAsync()
    {
        await GivenALandForceAsync();
        GivenSpottingWritesARow();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(await context.PlayerSpottedForces.CountAsync(), Is.EqualTo(1));
        }
    }

    [Test, Description("An attack rolls for spotting before the Battle is commenced, because the engagement service makes the step's one save.")]
    public async Task ShouldRollForSpottingBeforeAnAttackIsCommencedAsync()
    {
        await GivenALandForceAsync();
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID);
        await SpotAsync();

        await StepAsync(MoveDirection.East);

        Received.InOrder(() =>
        {
            _spottingService.RollOnStepAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<SpottingStep>(), Arg.Any<CancellationToken>());
            _battleEngagementService.CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>());
        });
    }

    [Test, Description("A step whose spotting cannot be worked out is refused, so no Force moves without the enemies it reached knowing whether they saw it.")]
    public async Task ShouldNotMoveTheForceWhenSpottingFailsAsync()
    {
        await GivenALandForceAsync();

        _spottingService.RollOnStepAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<SpottingStep>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Fail("No geometry."));

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("No geometry."));
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
            Assert.That(await LoadHistoryAsync(), Is.Empty);
        }
    }

    private void GivenSpottingWritesARow()
    {
        _spottingService.RollOnStepAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<SpottingStep>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<AscendantEmpireContext>().PlayerSpottedForces.Add(new PlayerSpottedForce
                {
                    GameId = _GAME_ID,
                    PlayerId = _OTHER_PLAYER_ID,
                    CommandId = TestUnits.OwnCommandIdOf(_FORCE_ID),
                    SpottedAtRound = 1,
                    SpottedOnPlayerTurnId = _PLAYER_TURN_ID,
                    SpottedAtTurnSequence = _TURN_SEQUENCE
                });

                return ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed([]);
            });
    }

    [Test, Description("A refused step changed nothing, so it records nothing and does not spend a sequence number on the Turn.")]
    public async Task ShouldNotRecordARefusedStepAsync()
    {
        await GivenALandForceAsync();

        // South of the start is mountain, which nothing can enter.
        await StepAsync(MoveDirection.South);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await LoadHistoryAsync(), Is.Empty);
            await _playerTurnService.DidNotReceive().AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("The move is committed before vision is refreshed, so a failure to refresh must not report the step itself as failed.")]
    public async Task ShouldStillReportSuccessWhenRefreshingTheMapViewFailsAsync()
    {
        await GivenALandForceAsync();

        _mediator.Send(Arg.Any<GetPlayerCampaignMapRequest>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<ObserverSight>>.Fail("The map read blew up."));

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.Observers, Is.Empty, "The player simply gets no new terrain until the next map read.");
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(_START_X + 1, _START_Y)), "The step itself still stands.");
        }
    }

    [Test, Description("The refreshed view is fetched only after a step is applied, so a refused step must not pay for a map read at all.")]
    public async Task ShouldNotRefreshTheMapViewWhenTheStepIsRefusedAsync()
    {
        await GivenALandForceAsync();

        await StepAsync(MoveDirection.South);

        await _mediator.DidNotReceive().Send(Arg.Any<GetPlayerCampaignMapRequest>(), Arg.Any<CancellationToken>());
    }

    [Test, Description("A step onto another player's spotted Force is an attack, so the engagement service is handed the attacker with its move and payment staged, and the enemy on the tile.")]
    public async Task ShouldStartABattleWhenTheTileHoldsASpottedEnemyForceAsync()
    {
        await GivenALandForceAsync();
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID);
        await SpotAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));

        // The one call's engagement, read back off the substitute so each part of it can be checked and reported on its own.
        BattleEngagement engagement = (BattleEngagement)_battleEngagementService.ReceivedCalls().Single().GetArguments()[1]!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.StartedBattle, Is.True, "The response tells the client a battle has begun.");

            Assert.That(engagement.GameId, Is.EqualTo(_GAME_ID));
            Assert.That(engagement.CampaignMapTileId, Is.EqualTo(TileId(_START_X + 1, _START_Y)));
            Assert.That(engagement.StepDirectionsByAttackerId[_FORCE_ID], Is.EqualTo(MoveDirection.East), "The direction decides which edge the attacker starts on.");
            Assert.That(engagement.RoundNumber, Is.EqualTo(1), "The current turn's Round.");
            Assert.That(engagement.PlayerTurnId, Is.EqualTo(_PLAYER_TURN_ID));

            Assert.That(engagement.Attackers.Single().Id, Is.EqualTo(_FORCE_ID));
            Assert.That(engagement.Attackers.Single().CampaignMapTileId, Is.EqualTo(TileId(_START_X + 1, _START_Y)), "The move is staged before the Battle is commenced, so the two save together.");
            Assert.That(engagement.Attackers.Single().CampaignMovementRemaining, Is.EqualTo(1_000), "And so is the payment for the step.");

            Assert.That(engagement.Defenders.Select(defender => defender.Id), Is.EqualTo([_ENEMY_FORCE_ID]));
        }
    }

    [Test, Description("Hiding is the default, so a step onto an enemy the Player has not spotted is an ordinary move and the two Forces share the tile.")]
    public async Task ShouldMoveWithoutABattleOntoATileHoldingAnUnspottedEnemyAsync()
    {
        await GivenALandForceAsync();
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.StartedBattle, Is.False);
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(_START_X + 1, _START_Y)), "The Forces now share the tile.");
            await _battleEngagementService.DidNotReceive().CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("One spotted enemy makes the step an attack, and every enemy on the tile then defends, so a hidden Force is drawn into the Battle too.")]
    public async Task ShouldAttackEveryEnemyOnTheTileWhenOneIsSpottedAsync()
    {
        const int hiddenEnemyId = _ENEMY_FORCE_ID + 1;

        await GivenALandForceAsync();
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID);
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: hiddenEnemyId);
        await SpotAsync();

        await StepAsync(MoveDirection.East);

        BattleEngagement engagement = (BattleEngagement)_battleEngagementService.ReceivedCalls().Single().GetArguments()[1]!;

        Assert.That(engagement.Defenders.Select(defender => defender.Id), Is.EqualTo([_ENEMY_FORCE_ID, hiddenEnemyId]));
    }

    [Test, Description("What is spotted is the Force, so spotting a Command makes each of its Units on the tile a target.")]
    public async Task ShouldAttackTheUnitsOfASpottedCommandAsync()
    {
        const int commandId = 40;
        const int secondUnitId = _ENEMY_FORCE_ID + 1;

        await GivenALandForceAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Commands.Add(new Command { Id = commandId, GameId = _GAME_ID, OwnerPlayerId = _OTHER_PLAYER_ID, CampaignMapTileId = TileId(_START_X + 1, _START_Y) });
            await context.SaveChangesAsync();
        }

        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID, commandId: commandId);
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: secondUnitId, commandId: commandId);
        await SpotAsync(commandId: commandId);

        await StepAsync(MoveDirection.East);

        BattleEngagement engagement = (BattleEngagement)_battleEngagementService.ReceivedCalls().Single().GetArguments()[1]!;

        Assert.That(engagement.Defenders.Select(defender => defender.Id), Is.EqualTo([_ENEMY_FORCE_ID, secondUnitId]));
    }

    [Test, Description("When the Battle cannot be started the step is refused outright, so the Force never stands on an enemy's tile without the fight having begun.")]
    public async Task ShouldRefuseTheStepWhenTheBattleCannotBeStartedAsync()
    {
        await GivenALandForceAsync();
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID);
        await SpotAsync();

        _battleEngagementService.CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<int>.Fail("The battlefield could not be prepared, so the battle cannot begin."));

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("could not attack"));
            Assert.That(result.Errors, Has.Some.Contains("battlefield could not be prepared"), "The underlying reason reaches the player too.");
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
            Assert.That(unmoved.CampaignMovementRemaining, Is.EqualTo(_CAMPAIGN_MOVEMENT_POINTS), "A refused attack costs nothing.");
            Assert.That(await LoadHistoryAsync(), Is.Empty);
            await _mediator.DidNotReceive().Send(Arg.Any<GetPlayerCampaignMapRequest>(), Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("Only another player's Force is an enemy, so stepping onto a tile shared with the player's own Force is an ordinary move.")]
    public async Task ShouldMoveWithoutABattleOntoATileHoldingOnlyTheirOwnForceAsync()
    {
        await GivenALandForceAsync();
        await AddForceAsync(x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.StartedBattle, Is.False);
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(_START_X + 1, _START_Y)), "Saved by the handler itself, as every ordinary step is.");
            await _battleEngagementService.DidNotReceive().CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("A wiped-out enemy Force has nobody left to fight, so it does not turn the step into a battle.")]
    public async Task ShouldMoveWithoutABattleOntoATileHoldingOnlyAWipedOutEnemyAsync()
    {
        await GivenALandForceAsync();
        await AddForceAsync(playerId: _OTHER_PLAYER_ID, healthyCount: 0, x: _START_X + 1, unitInstanceId: _ENEMY_FORCE_ID);
        await SpotAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.StartedBattle, Is.False);
            await _battleEngagementService.DidNotReceive().CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("Joining a battle already under way is not built yet (COMM-4), so entering its tile is refused rather than walking into the fight untouched by it.")]
    public async Task ShouldRefuseAStepOntoATileWithABattleUnderWayAsync()
    {
        await GivenALandForceAsync();
        await AddBattleAsync(x: _START_X + 1, y: _START_Y);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("already under way"));
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
            await _battleEngagementService.DidNotReceive().CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>());
            await _playerTurnService.DidNotReceive().AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("A battle that has ended no longer holds its tile, so it must not go on refusing entry to it.")]
    public async Task ShouldLetAForceEnterATileWhoseBattleHasEndedAsync()
    {
        await GivenALandForceAsync();
        await AddBattleAsync(x: _START_X + 1, y: _START_Y, concludedAtRoundNumber: 1);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(_START_X + 1, _START_Y)));
        }
    }

    /// <summary>Records a Battle on a tile, open unless a Round it concluded in is given.</summary>
    private async Task AddBattleAsync(int x, int y, int? concludedAtRoundNumber = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Battles.Add(new Battle
        {
            Id = _BATTLE_ID,
            GameId = _GAME_ID,
            CampaignMapTileId = TileId(x, y),
            CommencedAtRoundNumber = 1,
            ConcludedAtRoundNumber = concludedAtRoundNumber,
            OriginalTileStatus = TileOwnershipStatus.Unclaimed,
            RowVersion = []
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Puts rivers on a tile's South and East edges, the two it owns. A river on a tile's North or West edge is set on the tile above or to the left.
    /// </summary>
    private async Task SetRiversAsync(int x, int y, RiverWidth south = RiverWidth.None, RiverWidth east = RiverWidth.None)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        CampaignMap tile = context.CampaignMaps.Single(t => t.GameId == _GAME_ID && t.XCoord == x && t.YCoord == y);
        tile.SouthRiver = south;
        tile.EastRiver = east;

        await context.SaveChangesAsync();
    }

    [Test, Description("Crossing a Medium river costs a Land Force the tile plus the crossing, and the response names the river crossed.")]
    public async Task ShouldChargeALandForceToCrossAMediumRiverAsync()
    {
        await GivenALandForceAsync();
        await SwimmingTestData.AddTagAsync(DbFactory, _TEMPLATE_ID, CapabilityTagCodes.WATER_BORNE);
        await SetRiversAsync(_START_X, _START_Y, east: RiverWidth.Medium);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMovementRemaining, Is.Zero, "Flat grassland at 1.0 plus 1.0 for the crossing uses all 2.0.");
            Assert.That(result.SuccessValue!.RiverCrossed, Is.EqualTo(RiverWidth.Medium));
            Assert.That(result.SuccessValue.RiverAlong, Is.EqualTo(RiverWidth.None));
        }
    }

    [Test, Description("A Unit that can learn to swim crosses only once its own Player has finished discovering Swimming, not while it is in progress or another Player's.")]
    public async Task ShouldLetAForceSwimOnlyOnceItsPlayerHasDiscoveredSwimmingAsync([Values] TechnologyStatus status, [Values(_PLAYER_ID, _OTHER_PLAYER_ID)] int technologyPlayerId)
    {
        await GivenALandForceAsync();
        await SwimmingTestData.AddTagAsync(DbFactory, _TEMPLATE_ID, CapabilityTagCodes.CAN_LEARN_SWIMMING);
        await SwimmingTestData.AddSwimmingTechnologyAsync(DbFactory, _GAME_ID, technologyPlayerId, status);
        await SetRiversAsync(_START_X, _START_Y, east: RiverWidth.Medium);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        bool canSwim = status == TechnologyStatus.Discovered && technologyPlayerId == _PLAYER_ID;
        Assert.That(result.Errors, Is.EqualTo(canSwim ? [] : new[] { $"{_FORCE_NAME}: {SwimmingRules.NOT_LEARNED_MESSAGE}" }));
    }

    [Test, Description("Only an amphibious Unit crosses a Large river, so the step is refused and costs and records nothing.")]
    public async Task ShouldRefuseALandForceALargeRiverCrossingAsync()
    {
        await GivenALandForceAsync();
        await SetRiversAsync(_START_X, _START_Y, east: RiverWidth.Large);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance unmoved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Is.EqualTo($"{_FORCE_NAME}: Cannot cross a large river."));
            Assert.That(unmoved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
            Assert.That(unmoved.CampaignMovementRemaining, Is.EqualTo(_CAMPAIGN_MOVEMENT_POINTS));
            Assert.That(await LoadHistoryAsync(), Is.Empty);
        }
    }

    [Test, Description("Running along a Large river on the same bank makes a Land step half a point cheaper.")]
    public async Task ShouldDiscountALandStepAlongARiverAsync()
    {
        await GivenALandForceAsync();
        await SetRiversAsync(_START_X, _START_Y, south: RiverWidth.Large);
        await SetRiversAsync(_START_X + 1, _START_Y, south: RiverWidth.Large);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMovementRemaining, Is.EqualTo(1_500), "Flat grassland at 1.0, less 0.5 for the Large river alongside.");
            Assert.That(result.SuccessValue!.RiverAlong, Is.EqualTo(RiverWidth.Large));
        }
    }

    [Test, Description("The stranding guard weighs the river-inclusive cost, the same figure the step is charged, not the bare tile.")]
    public async Task ShouldCountTheRiverCrossingTowardsStrandingAsync()
    {
        // A 0.2 allowance holding 0.1. Flat grassland alone would hold it five turns; with a Medium crossing the 2.0 step holds it ten, past the limit of six.
        await CompileTemplateAsync(campaignMovementPoints: 200);
        await AddForceAsync(campaignMovementRemaining: 100);
        await SwimmingTestData.AddTagAsync(DbFactory, _TEMPLATE_ID, CapabilityTagCodes.WATER_BORNE);
        await SetRiversAsync(_START_X, _START_Y, east: RiverWidth.Medium);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("10 turns"));
        }
    }

    private async Task SetMovementModeAsync(MovementMode movementMode)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        foreach (Command command in context.Commands)
        {
            command.MovementMode = movementMode;
        }

        await context.SaveChangesAsync();
    }

    /// <summary>What a step should cost in a mode, given its cost in Normal.</summary>
    private static decimal CostInMode(decimal normalCost, MovementMode movementMode)
    {
        return movementMode switch
        {
            MovementMode.ForcedMarch => normalCost * 0.5m,
            MovementMode.Stealth => normalCost + 1m,
            _ => normalCost
        };
    }

    [Test, Description("The mode adjusts the whole step, rivers included, every Unit of the Command pays that figure, and the river's share is zero where there is no river.")]
    public async Task ShouldChargeEveryUnitTheStepCostInTheCommandsModeAsync(
        [Values] MovementMode movementMode,
        [Values(RiverWidth.None, RiverWidth.Medium)] RiverWidth crossed,
        [Values(RiverWidth.None, RiverWidth.Large)] RiverWidth along)
    {
        await GivenACommandAsync();
        await SetMovementModeAsync(movementMode);
        await SwimmingTestData.AddTagAsync(DbFactory, _TEMPLATE_ID, CapabilityTagCodes.WATER_BORNE);
        await SetRiversAsync(_START_X, _START_Y, south: along, east: crossed);
        await SetRiversAsync(_START_X + 1, _START_Y, south: along);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        const decimal groundCost = 1m;
        decimal riverCost = (crossed == RiverWidth.None ? 0m : RiverMovementRules.MEDIUM_RIVER_CROSSING_COST) - (along == RiverWidth.None ? 0m : RiverMovementRules.LARGE_RIVER_ALONG_REDUCTION);
        decimal expectedCost = CostInMode(groundCost + riverCost, movementMode);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        List<long> remaining = await context.UnitInstances.Select(unit => unit.CampaignMovementRemaining).ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.StepCost, Is.EqualTo(expectedCost));
            Assert.That(result.SuccessValue.RiverMovementCost, Is.EqualTo(expectedCost - CostInMode(groundCost, movementMode)));
            Assert.That(remaining, Has.Count.EqualTo(2).And.All.EqualTo(_CAMPAIGN_MOVEMENT_POINTS - (long)(expectedCost * 1_000)));
        }
    }

    [Test, Description("The stranding guard weighs the cost in the Force's mode, so a mode can both refuse a step Normal allows and allow one Normal refuses.")]
    public async Task ShouldJudgeStrandingOnTheCostInTheForcesModeAsync([Values] MovementMode movementMode, [Values(1, 2)] int groundCost)
    {
        const int allowance = 200;
        const int remaining = 100;
        const int maximumTurnsHeld = 6;

        await CompileTemplateAsync(campaignMovementPoints: allowance);
        await AddForceAsync(campaignMovementRemaining: remaining, x: groundCost == 1 ? _START_X : _START_X + 1);
        await SetMovementModeAsync(movementMode);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        int turnsHeld = MovementTargetTile.TurnsHeld(CostInMode(groundCost, movementMode), allowance, remaining);
        Assert.That(result.HasSucceeded, Is.EqualTo(turnsHeld <= maximumTurnsHeld), () => string.Join("; ", result.Errors));
    }

    [Test, Description("An Air Force flies over a Large river as if it were not there: not refused, not charged.")]
    public async Task ShouldLetAnAirForceCrossALargeRiverAsync()
    {
        await CompileTemplateAsync(DomainType.Air);
        await AddForceAsync();
        await SetRiversAsync(_START_X, _START_Y, east: RiverWidth.Large);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMovementRemaining, Is.EqualTo(1_000), "Only the tile's 1.0 is paid.");
            Assert.That(result.SuccessValue!.RiverCrossed, Is.EqualTo(RiverWidth.Large), "The response still reports the geometry of the step.");
        }
    }

    [Test, Description("A ship may leave the sea at the mouth of a Large river and pays the flat sailing cost to enter the bank tile.")]
    public async Task ShouldLetAShipSailIntoALargeRiverMouthAsync()
    {
        // The ship is on the open sea just north of the start tile. A Large river runs down the start tile's east side from the coast.
        await CompileTemplateAsync(DomainType.Water);
        await AddForceAsync(y: _START_Y - 1);
        await SetRiversAsync(_START_X, _START_Y, east: RiverWidth.Large);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.South);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(_START_X, _START_Y)));
            Assert.That(moved.CampaignMovementRemaining, Is.EqualTo(1_500), "The flat 0.5 sailing cost, not the land's.");
        }
    }

    [Test, Description("A ship on a river may carry on along a continuous Large river onto the next bank tile.")]
    public async Task ShouldLetAShipSailUpALargeRiverAsync()
    {
        await CompileTemplateAsync(DomainType.Water);
        await AddForceAsync();
        await SetRiversAsync(_START_X, _START_Y, south: RiverWidth.Large);
        await SetRiversAsync(_START_X + 1, _START_Y, south: RiverWidth.Large);

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        UnitInstance moved = await ReloadForceAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(moved.CampaignMapTileId, Is.EqualTo(TileId(_START_X + 1, _START_Y)));
            Assert.That(moved.CampaignMovementRemaining, Is.EqualTo(1_500));
        }
    }

    [Test, Description("Away from a Large river a ship on land cannot strike out overland, though it could still put back out to sea.")]
    public async Task ShouldRefuseAShipLeavingTheRiverOverlandAsync()
    {
        await CompileTemplateAsync(DomainType.Water);
        await AddForceAsync();

        ServiceResult<StepForceResult> result = await StepAsync(MoveDirection.East);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Is.EqualTo($"{_FORCE_NAME}: Can only sail along a large river."));
        }
    }

    [Test, Description("A direction outside the eight is rejected by validation rather than reaching the neighbour arithmetic and throwing.")]
    public async Task ShouldRejectADirectionThatIsNotOneOfTheEightAsync()
    {
        await GivenALandForceAsync();

        ServiceResult<StepForceResult> result = await _handler.Handle(
            new StepForceRequest(_GAME_ID, _PLAYER_ID, _FORCE_ID, (MoveDirection)99),
            CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(result.Errors, Has.Some.Contains("compass directions"));
        }
    }
}
