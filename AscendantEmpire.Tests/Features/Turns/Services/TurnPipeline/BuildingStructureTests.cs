using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndTurn;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="BuildingStructure"/>: which Structures a Turn advances, by how much, and what finishing one does to the tile under it.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The process itself only queries, updates and saves; the writing of progress and its history row is <c>IStructureLifecycleWriter</c>'s, which is
/// substituted here - it allocates its sequence with raw SQL, and what it writes is covered by its own fixtures. What this pins is the choosing and the arithmetic: which
/// Structures are picked up, what target each is advanced to, and the ownership written when one completes.
/// </para>
/// <para>
/// The substitute applies the progress itself, exactly as the real writer does, so the completion the process reads back afterwards is the one a real run would see.
/// </para>
/// </remarks>
[TestFixture]
internal class BuildingStructureTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;
    private const int _PLAYER_TURN_ID = 4;
    private const int _ROUND_NUMBER = 7;

    /// <summary>A kind taking twice the fixture's per-Turn rate, so the Forces below build it in two Turns.</summary>
    private const int _TWO_TURN_STRUCTURE_ID = 10;

    /// <summary>A kind taking exactly the per-Turn rate, so it goes up in one Turn.</summary>
    private const int _ONE_TURN_STRUCTURE_ID = 11;

    /// <summary>A kind taking three times the rate, so a build lasting several Turns is exercised.</summary>
    private const int _THREE_TURN_STRUCTURE_ID = 12;

    /// <summary>A kind taking two and a half times the rate, so the last Turn of its build is a part Turn.</summary>
    private const int _UNEVEN_STRUCTURE_ID = 14;

    /// <summary>A kind that needs no building at all - a marker, like the totem pole - which finishes the Turn it is founded in.</summary>
    private const int _NO_WORK_STRUCTURE_ID = 13;

    /// <summary>
    /// The work one Turn of the fixture's builder does, raw Scale-1,000.
    /// </summary>
    /// <remarks>
    /// An arbitrary round number: this fixture is about the arithmetic of advancing, not about the formula, which <c>ConstructionRateCalculatorTests</c> owns. A seeded
    /// builder of <see cref="_BUILDER_HEALTHY"/> at Power 1.0 on a full Turn does exactly this, so a kind's work divided by it is how many Turns it takes.
    /// </remarks>
    private const long _POINTS_PER_TURN = 1_000_000;

    private const int _BUILDER_TEMPLATE_ID = 5;
    private const long _BUILDER_POWER_RAW = 1_000;
    private const long _BUILDER_MOVEMENT_POINTS = 1_000;
    private const int _BUILDER_HEALTHY = (int)(_POINTS_PER_TURN / _BUILDER_POWER_RAW);

    // A captive cohort rather than the owner's civilians, so a hard-coded cohort on the way to the settlement would show.
    private const int _BUILDER_POPULATION_ASSET_ID = 77;
    private const int _BUILDER_NATIONALITY_PLAYER_ID = 99;
    private const int _BUILDER_CONTROLLED_SINCE_ROUND = 3;
    private const int _BUILDER_HOME_SETTLEMENT_ID = 60;

    /// <summary>Builder ids sit clear of structure ids, so a test can name a structure's builder from the structure alone.</summary>
    private const int _BUILDER_ID_OFFSET = 1_000;

    /// <summary>Some work done but not all of it, for the Structures a Turn is supposed to leave exactly as it found them.</summary>
    private const long _PART_BUILT = _POINTS_PER_TURN / 5;

    /// <summary>The map is 9 x 9 with its (0, 0) at id 60, which puts <see cref="_TILE_ID"/> at the middle of it rather than on an edge.</summary>
    private const int _MAP_OFFSET_ID = 60;

    private const int _MAP_WIDTH = 9;
    private const int _MAP_HEIGHT = 9;

    /// <summary>The tile every Structure in this fixture stands on: (4, 4), the centre of the grid, so a territory radius has neighbours on every side.</summary>
    private const int _TILE_ID = 100;

    private const int _TILE_X = 4;
    private const int _TILE_Y = 4;

    private IStructureLifecycleWriter _lifecycleWriter = null!;
    private IForceLifecycleWriter _forceLifecycleWriter = null!;
    private ISettlementCompletionService _settlementCompletionService = null!;
    private BuildingStructure _process = null!;

    [SetUp]
    public void SetUpProcess()
    {
        _lifecycleWriter = Substitute.For<IStructureLifecycleWriter>();

        // Stands in for the real writer: applies the progress and stamps the completion Turn, which is what the process reads back to decide whether to claim the tile.
        // Written through the tracker because both properties are init-only, exactly as the real writer does it.
        _lifecycleWriter
            .ProgressAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<StructureInstance>(), Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var context = call.ArgAt<AscendantEmpireContext>(0);
                var structure = call.ArgAt<StructureInstance>(1);
                long target = call.ArgAt<long>(2);
                int playerTurnId = call.ArgAt<int>(3);

                // The kind comes from the process's own Include, which is what the real writer reads the total from too.
                long buildPointsRequired = structure.Structure?.BuildPointsRequired ?? 0;

                var entry = context.Entry(structure);
                entry.Property(s => s.BuildPointsProgress).CurrentValue = Math.Min(target, buildPointsRequired);

                if (target >= buildPointsRequired)
                {
                    entry.Property(s => s.CompletedOnTurnId).CurrentValue = playerTurnId;
                }

                return Task.FromResult(ServiceResultBase.Succeed());
            });

        // The geometry is substituted because IGameContextService reads the Game and its Players, none of which this fixture is about. Everything downstream of it is
        // real: the territory reader and the writer are the ones a live Turn uses, so what is pinned here is what actually reaches the tiles.
        IGameContextService gameContextService = Substitute.For<IGameContextService>();

        gameContextService
            .GetGameContexts(Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResultBase.ServiceResult<IReadOnlyCollection<GameContext>>.Succeed(
            [
                new GameContext
                {
                    GameId = _GAME_ID,
                    GameName = "Territory",
                    NumberOfPlayers = 2,
                    MapWidth = _MAP_WIDTH,
                    MapHeight = _MAP_HEIGHT,
                    CampaignMapOffsetId = _MAP_OFFSET_ID,
                    HasHorizontalWrapping = false,
                    HasVerticalWrapping = false,
                    Players = []
                }
            ]));

        ICampaignTerritoryReader territoryReader = new CampaignTerritoryReader();

        ITileTerritoryService territoryService = new TileTerritoryService(
            NullLogger<TileTerritoryService>.Instance,
            territoryReader,
            gameContextService);

        // Stands in for the real writer, which allocates its history sequence with raw SQL: removes the Force, which is all this process relies on.
        _forceLifecycleWriter = Substitute.For<IForceLifecycleWriter>();

        _forceLifecycleWriter
            .AbsorbAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<UnitInstance>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.ArgAt<AscendantEmpireContext>(0).UnitInstances.Remove(call.ArgAt<UnitInstance>(1));

                return Task.FromResult(ServiceResultBase.Succeed());
            });

        _settlementCompletionService = Substitute.For<ISettlementCompletionService>();

        _settlementCompletionService
            .SetUpCompletedSettlementsAsync(
                Arg.Any<AscendantEmpireContext>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<IReadOnlyCollection<int>>(),
                Arg.Any<IReadOnlyCollection<BuilderCargo>>(),
                Arg.Any<IReadOnlyCollection<BuilderPeople>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ServiceResultBase.Succeed()));

        _process = new BuildingStructure(
            _lifecycleWriter,
            _forceLifecycleWriter,
            gameContextService,
            territoryReader,
            territoryService,
            _settlementCompletionService,
            NullLogger<BuildingStructure>.Instance);
    }

    [Test, Description("Only what was finished this turn is set up, so a village still being built gets no bank and no place in a network.")]
    public async Task ShouldSetUpOnlyTheStructuresCompletedThisTurnAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedStructureAsync(id: 2, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0);

        await _process.ProcessAsync(Context());

        await _settlementCompletionService.Received(1).SetUpCompletedSettlementsAsync(
            Arg.Any<AscendantEmpireContext>(),
            _GAME_ID,
            _PLAYER_ID,
            Arg.Is<IReadOnlyCollection<int>>(ids => ids.Count == 1 && ids.Contains(1)),
            Arg.Any<IReadOnlyCollection<BuilderCargo>>(),
            Arg.Any<IReadOnlyCollection<BuilderPeople>>(),
            Arg.Any<CancellationToken>());
    }

    [TestCase(true, Description = "An absorbed builder's cargo is handed on to be banked, because its own bank is removed with it.")]
    [TestCase(false, Description = "A builder that could not be removed keeps its cargo, so handing it on as well would duplicate it.")]
    public async Task ShouldHandOnTheCargoOfAnAbsorbedBuilderOnlyAsync(bool isAbsorbed)
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.AssetBanks.Add(new AssetBank
            {
                PlayerId = _PLAYER_ID,
                Kind = AssetBankKind.Unit,
                UnitInstanceId = BuilderIdOf(1),
                NetworkKey = Guid.NewGuid(),
                Balances = [new AssetBankBalance { AssetId = 30, Quantity = 4_500 }]
            });

            await seed.SaveChangesAsync();
        }

        if (!isAbsorbed)
        {
            _forceLifecycleWriter
                .AbsorbAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<UnitInstance>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(ServiceResultBase.Fail("Refused for the test.")));
        }

        await _process.ProcessAsync(Context());

        BuilderCargo[] expected = isAbsorbed ? [new BuilderCargo(StructureInstanceId: 1, AssetId: 30, RawQuantity: 4_500)] : [];

        await _settlementCompletionService.Received(1).SetUpCompletedSettlementsAsync(
            Arg.Any<AscendantEmpireContext>(),
            _GAME_ID,
            _PLAYER_ID,
            Arg.Any<IReadOnlyCollection<int>>(),
            Arg.Is<IReadOnlyCollection<BuilderCargo>>(cargo => cargo.SequenceEqual(expected)),
            Arg.Any<IReadOnlyCollection<BuilderPeople>>(),
            Arg.Any<CancellationToken>());
    }

    [Test, Description("A two-turn structure gains half its build each turn, so a village founded this turn is half built when the turn ends.")]
    public async Task ShouldAdvanceATwoTurnStructureToHalfBuiltAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0);

        await _process.ProcessAsync(Context());

        StructureInstance structure = await ReloadAsync(1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(structure.BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN), "One Turn of work, which is half of this kind.");
            Assert.That(structure.CompletedOnTurnId, Is.Null, "Still being built.");
        }
    }

    [Test, Description("A second turn on a half-built two-turn structure finishes it, which is what makes a village founded on turn 4 complete during turn 6.")]
    public async Task ShouldCompleteATwoTurnStructureOnItsSecondTurnAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: _POINTS_PER_TURN);

        await _process.ProcessAsync(Context());

        StructureInstance structure = await ReloadAsync(1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(structure.BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN * 2), "All of this kind's work.");
            Assert.That(structure.CompletedOnTurnId, Is.EqualTo(_PLAYER_TURN_ID));
        }
    }

    [Test, Description("A one-turn structure finishes at the end of the turn it was founded in, which is what makes a camp complete a turn after founding.")]
    public async Task ShouldCompleteAOneTurnStructureInOneTurnAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);

        await _process.ProcessAsync(Context());

        Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN), "All of this kind's work, done in its one Turn.");
    }

    [Test, Description("A multi-turn build gains one turn of work per turn and finishes on the turn its total is met, no sooner.")]
    public async Task ShouldAdvanceAThreeTurnStructureOneTurnOfWorkAtATimeAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _THREE_TURN_STRUCTURE_ID, buildPointsProgress: 0);

        await _process.ProcessAsync(Context());
        Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN));

        await _process.ProcessAsync(Context());
        Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN * 2));

        await _process.ProcessAsync(Context());

        StructureInstance structure = await ReloadAsync(1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(structure.BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN * 3));
            Assert.That(structure.CompletedOnTurnId, Is.EqualTo(_PLAYER_TURN_ID));
        }
    }

    /// <summary>
    /// Two and a half Turns of work takes three Turns, because the last part Turn is still a whole Turn of waiting - which is what
    /// <c>ConstructionRateCalculator.CalculateTurnsToComplete</c> rounds up to and tells the player when they found.
    /// </summary>
    /// <remarks>
    /// The regression this pins: while progress was a percentage, the step looked ahead and finished anything within one step of the end, so this build completed on its
    /// second Turn and beat the figure the settle dialog had promised.
    /// </remarks>
    [Test, Description("A build whose work does not divide evenly into its rate takes the whole extra turn rather than finishing early on a part turn.")]
    public async Task ShouldNotFinishAnUnevenlyDividedBuildEarlyAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _UNEVEN_STRUCTURE_ID, buildPointsProgress: 0);

        await _process.ProcessAsync(Context());
        await _process.ProcessAsync(Context());

        StructureInstance afterTwoTurns = await ReloadAsync(1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(afterTwoTurns.BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN * 2), "Two turns of work, with half a turn still owed.");
            Assert.That(afterTwoTurns.CompletedOnTurnId, Is.Null, "Half a turn of work short is not finished.");
        }

        await _process.ProcessAsync(Context());

        StructureInstance afterThreeTurns = await ReloadAsync(1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(afterThreeTurns.BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN * 5 / 2), "Clamped to the total rather than overshooting it.");
            Assert.That(afterThreeTurns.CompletedOnTurnId, Is.EqualTo(_PLAYER_TURN_ID));
            Assert.That(ConstructionRateCalculator.CalculateTurnsToComplete(_POINTS_PER_TURN * 5 / 2, _POINTS_PER_TURN), Is.EqualTo(3),
                "The same three turns the player was told at founding.");
        }
    }

    /// <summary>
    /// The whole point of the points model: the same kind of Structure takes longer for a weaker builder. Two villages, one built by a Force half the size, and the slower
    /// one is half as far along after the same Turn.
    /// </summary>
    [Test, Description("Two structures of the same kind advance at their own builders' rates, so a village built by a smaller force is further behind after the same turn.")]
    public async Task ShouldAdvanceEachStructureAtItsOwnBuildersRateAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedStructureAsync(id: 2, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0, builderHealthy: _BUILDER_HEALTHY / 2);

        await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN));
            Assert.That((await ReloadAsync(2)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN / 2), "Half the rate is half the progress.");
        }
    }

    [Test, Description("A kind that needs no work is finished outright on its first turn, which is how a planted marker differs from a raised building.")]
    public async Task ShouldFinishAStructureThatNeedsNoWorkAtOnceAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _NO_WORK_STRUCTURE_ID, buildPointsProgress: 0);

        await _process.ProcessAsync(Context());

        StructureInstance structure = await ReloadAsync(1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(structure.BuildPointsProgress, Is.Zero, "There was no work to do, so none was done - the stamp is what says it is finished.");
            Assert.That(structure.CompletedOnTurnId, Is.EqualTo(_PLAYER_TURN_ID));
        }
    }

    [Test, Description("A structure nobody is building makes no progress, whatever rate it carries, because the work is the builder's and a site without one is discontinued.")]
    public async Task ShouldNotAdvanceAStructureWithNoBuilderAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: _PART_BUILT, withBuilder: false);

        string summary = await _process.ProcessAsync(Context());

        StructureInstance structure = await ReloadAsync(1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(summary, Is.Empty);
            Assert.That(structure.BuildPointsProgress, Is.EqualTo(_PART_BUILT), "Left exactly where it stopped.");
            Assert.That(structure.CompletedOnTurnId, Is.Null);
            await _lifecycleWriter.DidNotReceiveWithAnyArgs().ProgressAsync(default!, default!, default, default, default);
        }
    }

    [Test, Description("The rate is worked out afresh from the builder each turn, so a builder that has lost half its people builds at half the rate it was founded with.")]
    public async Task ShouldRecalculateTheRateFromTheBuilderAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _THREE_TURN_STRUCTURE_ID, buildPointsProgress: 0, builderHealthy: _BUILDER_HEALTHY / 2);

        await _process.ProcessAsync(Context());

        StructureInstance structure = await ReloadAsync(1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(structure.BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN / 2), "Half the hands, half the work.");
            Assert.That(structure.BuildPointsPerTurn, Is.EqualTo(_POINTS_PER_TURN / 2), "The stored rate follows the builder, not the founding.");
        }
    }

    [Test, Description("A builder builds with the movement it has left, so one that spent half its turn marching does half a turn's work.")]
    public async Task ShouldBuildWithOnlyTheMovementTheBuilderHasLeftAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _THREE_TURN_STRUCTURE_ID, buildPointsProgress: 0, builderMovementRemaining: _BUILDER_MOVEMENT_POINTS / 2);

        await _process.ProcessAsync(Context());

        Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN / 2));
    }

    [Test, Description("On completion the builder's people, wounded included, are handed on as the settlement's population, as the cohort they are and counted as they are now.")]
    public async Task ShouldMoveTheBuilderIntoTheSettlementOnCompletionAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0, builderInjured: 20);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await _process.ProcessAsync(Context());

        BuilderPeople[] expected =
        [
            new BuilderPeople(
                StructureInstanceId: 1,
                _BUILDER_POPULATION_ASSET_ID,
                _BUILDER_NATIONALITY_PLAYER_ID,
                _BUILDER_CONTROLLED_SINCE_ROUND,
                _BUILDER_HEALTHY,
                InjuredCount: 20,
                _BUILDER_HOME_SETTLEMENT_ID)
        ];

        await _settlementCompletionService.Received(1).SetUpCompletedSettlementsAsync(
            Arg.Any<AscendantEmpireContext>(),
            _GAME_ID,
            _PLAYER_ID,
            Arg.Any<IReadOnlyCollection<int>>(),
            Arg.Any<IReadOnlyCollection<BuilderCargo>>(),
            Arg.Is<IReadOnlyCollection<BuilderPeople>>(people => people.SequenceEqual(expected)),
            Arg.Any<CancellationToken>());
    }

    [Test, Description("A builder that could not be removed is released still holding its people, so handing them on to the settlement as well would count them twice.")]
    public async Task ShouldPassNoPeopleForABuilderThatWasReleasedAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        _forceLifecycleWriter
            .AbsorbAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<UnitInstance>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ServiceResultBase.Fail("Refused for the test.")));

        await _process.ProcessAsync(Context());

        await _settlementCompletionService.Received(1).SetUpCompletedSettlementsAsync(
            Arg.Any<AscendantEmpireContext>(),
            _GAME_ID,
            _PLAYER_ID,
            Arg.Any<IReadOnlyCollection<int>>(),
            Arg.Any<IReadOnlyCollection<BuilderCargo>>(),
            Arg.Is<IReadOnlyCollection<BuilderPeople>>(people => people.Count == 0),
            Arg.Any<CancellationToken>());
    }

    [Test, Description("The builder leaves the map when its structure is finished, so its people are in the settlement and nowhere else.")]
    public async Task ShouldRemoveTheBuilderOnCompletionAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.UnitInstances.AnyAsync(u => u.Id == BuilderIdOf(1)), Is.False);
            await _forceLifecycleWriter.Received(1).AbsorbAsync(
                Arg.Any<AscendantEmpireContext>(), Arg.Is<UnitInstance>(u => u.Id == BuilderIdOf(1)), _PLAYER_TURN_ID, Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("A structure that founds no settlement releases its builder rather than absorbing it, so a scout planting a marker carries on as the force it was.")]
    public async Task ShouldReleaseRatherThanAbsorbTheBuilderOfAStructureThatIsNoSettlementAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);

        string summary = await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance? builder = await context.UnitInstances.AsNoTracking().FirstOrDefaultAsync(u => u.Id == BuilderIdOf(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(summary, Is.Empty);
            Assert.That((await ReloadAsync(1)).CompletedOnTurnId, Is.EqualTo(_PLAYER_TURN_ID));
            Assert.That(builder, Is.Not.Null, "The builder stays on the map.");
            Assert.That(builder?.BuildingStructureInstanceId, Is.Null, "Released from the finished site.");
            await _forceLifecycleWriter.DidNotReceiveWithAnyArgs().AbsorbAsync(default!, default!, default, default);
            await _settlementCompletionService.Received(1).SetUpCompletedSettlementsAsync(
                Arg.Any<AscendantEmpireContext>(),
                _GAME_ID,
                _PLAYER_ID,
                Arg.Any<IReadOnlyCollection<int>>(),
                Arg.Is<IReadOnlyCollection<BuilderCargo>>(cargo => cargo.Count == 0),
                Arg.Is<IReadOnlyCollection<BuilderPeople>>(people => people.Count == 0),
                Arg.Any<CancellationToken>());
        }
    }

    [TestCase(false, Description = "A builder moving into its finished settlement takes its Command and orders with it, or every village founded would leave an empty Command behind.")]
    [TestCase(true, Description = "A builder abandoning its settlement takes its Command and orders with it, just as one that finishes does.")]
    public async Task ShouldDeleteTheBuildersCommandWhenItIsAbsorbedAsync(bool isAbandoning)
    {
        const int commandId = 40;

        await SeedCatalogueAsync();
        await SeedStructureAsync(
            id: 1,
            structureId: isAbandoning ? _THREE_TURN_STRUCTURE_ID : _ONE_TURN_STRUCTURE_ID,
            buildPointsProgress: 0,
            builderHealthy: isAbandoning ? _BUILDER_HEALTHY / 4 : _BUILDER_HEALTHY);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.Commands.Add(new Command { Id = commandId, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _TILE_ID });
            seed.ForceOrders.Add(new ForceOrder { GameId = _GAME_ID, CommandId = commandId, Participants = [new ForceOrderParticipant { UnitInstanceId = BuilderIdOf(1) }] });
            (await seed.UnitInstances.SingleAsync(unit => unit.Id == BuilderIdOf(1))).CommandId = commandId;

            await seed.SaveChangesAsync();
        }

        GivenTheRealWriterAbsorbs();

        string summary = await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(summary, Is.Empty);
            Assert.That(await context.UnitInstances.AnyAsync(unit => unit.Id == BuilderIdOf(1)), Is.False);
            Assert.That(await context.Commands.AnyAsync(), Is.False);
            Assert.That(await context.ForceOrders.AnyAsync(), Is.False);
            Assert.That(await context.ForceOrderParticipants.AnyAsync(), Is.False);
        }
    }

    /// <summary>Hands absorption to the real writer, with only its sequence allocation substituted, for what the stand-in does not do.</summary>
    private void GivenTheRealWriterAbsorbs()
    {
        IPlayerTurnService playerTurnService = Substitute.For<IPlayerTurnService>();
        playerTurnService.AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), _PLAYER_TURN_ID, 1, Arg.Any<CancellationToken>())
            .Returns(ServiceResultBase.ServiceResult<TurnSequenceBlock>.Succeed(new TurnSequenceBlock(1, 1)));

        var realWriter = new ForceLifecycleWriter(
            NullLogger<ForceLifecycleWriter>.Instance,
            playerTurnService,
            new AssetBankProvisioningService(NullLogger<AssetBankProvisioningService>.Instance, new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance)));

        _forceLifecycleWriter
            .AbsorbAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<UnitInstance>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => realWriter.AbsorbAsync(call.ArgAt<AscendantEmpireContext>(0), call.ArgAt<UnitInstance>(1), call.ArgAt<int>(2), call.ArgAt<CancellationToken>(3)));
    }

    [Test, Description("A builder that cannot be removed on completion is released rather than moved in, so its people are never counted twice nor left locked to a finished site.")]
    public async Task ShouldReleaseTheBuilderWhenItCannotBeRemovedAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        _forceLifecycleWriter
            .AbsorbAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<UnitInstance>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ServiceResultBase.Fail("Refused for the test.")));

        string summary = await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance builder = await context.UnitInstances.AsNoTracking().SingleAsync(u => u.Id == BuilderIdOf(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(summary, Does.Contain("Refused for the test."));
            Assert.That(builder.BuildingStructureInstanceId, Is.Null, "Not locked to a site that will never be processed again.");
        }
    }

    [Test, Description("A builder whose structure is not yet finished stays on the map and linked, and the settlement stays empty, until the work is done.")]
    public async Task ShouldKeepTheBuilderWhileStillUnderConstructionAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance? builder = await context.UnitInstances.AsNoTracking().FirstOrDefaultAsync(u => u.Id == BuilderIdOf(1));

        Assert.That(builder?.BuildingStructureInstanceId, Is.EqualTo(1));
    }

    [Test, Description("A builder too weak to finish within ten turns abandons the work: it is absorbed, not destroyed, so watchers are not told of a loss, and the site stays discontinued where it stopped.")]
    public async Task ShouldAbandonConstructionWhenTheBuilderNeedsMoreThanTenTurnsAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _THREE_TURN_STRUCTURE_ID, buildPointsProgress: _PART_BUILT, builderHealthy: _BUILDER_HEALTHY / 4);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        string summary = await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        StructureInstance structure = await ReloadAsync(1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(summary, Is.Empty);
            Assert.That(await context.UnitInstances.AnyAsync(u => u.Id == BuilderIdOf(1)), Is.False, "The builder is gone.");
            Assert.That(structure.BuildPointsProgress, Is.EqualTo(_PART_BUILT), "Left exactly where it stopped.");
            Assert.That(structure.CompletedOnTurnId, Is.Null);
            Assert.That(structure.RemovedOnTurnId, Is.Null, "The site stays on the map.");
            Assert.That(await context.Settlements.AnyAsync(s => s.Id == 50), Is.True, "The settlement stays with its site.");
            await _lifecycleWriter.DidNotReceiveWithAnyArgs().ProgressAsync(default!, default!, default, default, default);
            await _forceLifecycleWriter.Received(1).AbsorbAsync(
                Arg.Any<AscendantEmpireContext>(), Arg.Is<UnitInstance>(u => u.Id == BuilderIdOf(1)), _PLAYER_TURN_ID, Arg.Any<CancellationToken>());
            await _forceLifecycleWriter.DidNotReceiveWithAnyArgs().DestroyAsync(default!, default!, default, default);
        }
    }

    [Test, Description("The owner is told when settlers abandon a settlement, naming it, in the round the abandonment happened.")]
    public async Task ShouldNotifyTheOwnerWhenConstructionIsAbandonedAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _THREE_TURN_STRUCTURE_ID, buildPointsProgress: 0, builderHealthy: _BUILDER_HEALTHY / 4);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerNotification notification = await context.PlayerNotifications.AsNoTracking().SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(notification.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(notification.RoundNumber, Is.EqualTo(_ROUND_NUMBER));
            Assert.That(notification.NotificationType, Is.EqualTo(PlayerNotificationType.SettlementConstructionAbandoned));
            Assert.That(notification.SubjectType, Is.EqualTo(PlayerNotificationSubjectType.Settlement));
            Assert.That(notification.SubjectId, Is.EqualTo(50));
        }
    }

    [Test, Description("The ten-turn limit is a settlement's only, so a slow builder of any other structure keeps at it.")]
    public async Task ShouldKeepBuildingWhenTheSlowStructureIsNotASettlementAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _THREE_TURN_STRUCTURE_ID, buildPointsProgress: 0, builderHealthy: _BUILDER_HEALTHY / 4);

        await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.UnitInstances.AnyAsync(u => u.Id == BuilderIdOf(1) && u.BuildingStructureInstanceId == 1), Is.True);
            Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN / 4));
            await _forceLifecycleWriter.DidNotReceiveWithAnyArgs().AbsorbAsync(default!, default!, default, default);
        }
    }

    [Test, Description("A settlement's builder that needs exactly ten turns keeps building, because only more than ten is too long.")]
    public async Task ShouldKeepBuildingWhenTheBuilderNeedsExactlyTenTurnsAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _THREE_TURN_STRUCTURE_ID, buildPointsProgress: 0, builderHealthy: _BUILDER_HEALTHY * 3 / 10);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.UnitInstances.AnyAsync(u => u.Id == BuilderIdOf(1) && u.BuildingStructureInstanceId == 1), Is.True);
            Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN * 3 / 10));
            await _forceLifecycleWriter.DidNotReceiveWithAnyArgs().AbsorbAsync(default!, default!, default, default);
        }
    }

    [Test, Description("The estimate counts only the work still left, so a weak builder near the end of a long build carries on rather than giving up.")]
    public async Task ShouldKeepBuildingWhenLittleWorkIsLeftAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _THREE_TURN_STRUCTURE_ID, buildPointsProgress: _POINTS_PER_TURN * 2, builderHealthy: _BUILDER_HEALTHY / 4);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await _process.ProcessAsync(Context());

        Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN * 2 + _POINTS_PER_TURN / 4));
    }

    [Test, Description("A builder that cannot be removed is left building and the failure reported, so nobody is told of an abandonment that did not happen.")]
    public async Task ShouldLeaveTheBuilderWhenItCannotBeRemovedOnAbandonmentAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _THREE_TURN_STRUCTURE_ID, buildPointsProgress: 0, builderHealthy: _BUILDER_HEALTHY / 4);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        _forceLifecycleWriter
            .AbsorbAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<UnitInstance>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ServiceResultBase.Fail("Refused for the test.")));

        string summary = await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(summary, Does.Contain("Refused for the test."));
            Assert.That(await context.UnitInstances.AnyAsync(u => u.Id == BuilderIdOf(1) && u.BuildingStructureInstanceId == 1), Is.True);
            Assert.That(await context.PlayerNotifications.AnyAsync(), Is.False);
        }
    }

    [Test, Description("A finished structure's own tile becomes owned by its player, which is the design's rule that finishing a structure asserts ownership.")]
    public async Task ShouldClaimTheTileWhenAStructureCompletesAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);

        await _process.ProcessAsync(Context());

        CampaignMap tile = await ReloadTileAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tile.OwnedByPlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(tile.OwnedBySettlementId, Is.Null, "A structure that is nobody's settlement carries none onto the tile.");
        }
    }

    [Test, Description("A completed settlement's tile is owned through that settlement, which is what lets settlement-scoped modifiers reach the ground it holds.")]
    public async Task ShouldCarryTheSettlementOntoItsTileWhenItCompletesAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await _process.ProcessAsync(Context());

        CampaignMap tile = await ReloadTileAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tile.OwnedByPlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(tile.OwnedBySettlementId, Is.EqualTo(50));
        }
    }

    [Test, Description("A finished village owns a one-tile radius, so founding one gives its owner a three-by-three block rather than the ground under the hut.")]
    public async Task ShouldOwnAOneTileRadiusForACompletedVillageAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1, SettlementTier.Village);

        await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            for (int y = _TILE_Y - 1; y <= _TILE_Y + 1; y++)
            {
                for (int x = _TILE_X - 1; x <= _TILE_X + 1; x++)
                {
                    CampaignMap tile = await ReloadTileAtAsync(x, y);

                    Assert.That(tile.OwnedByPlayerId, Is.EqualTo(_PLAYER_ID), $"({x}, {y}) should be owned.");
                    Assert.That(tile.OwnedBySettlementId, Is.EqualTo(50), $"({x}, {y}) should carry the settlement, which is what lets a settlement-scoped modifier reach it.");
                }
            }
        }
    }

    [Test, Description("A village's radius stops at one tile, so the ground two tiles out stays wilderness.")]
    public async Task ShouldNotOwnBeyondTheVillageRadiusAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1, SettlementTier.Village);

        await _process.ProcessAsync(Context());

        Assert.That((await ReloadTileAtAsync(_TILE_X + 2, _TILE_Y)).OwnedByPlayerId, Is.Null);
    }

    [Test, Description("A camp owns the ground it stands on and no more, which is the whole difference between the two foundable tiers' territory.")]
    public async Task ShouldOwnOnlyItsOwnTileForACompletedCampAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1, SettlementTier.Camp, name: "Waystop");

        await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReloadTileAsync()).OwnedByPlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That((await ReloadTileAtAsync(_TILE_X + 1, _TILE_Y)).OwnedByPlayerId, Is.Null);
        }
    }

    [Test, Description("A village takes a mountain and a stretch of sea in its radius, because for ownership both are ordinary terrain.")]
    public async Task ShouldTakeMountainAndWaterInsideTheRadiusAsync()
    {
        await SeedCatalogueAsync();
        await PaintTileAsync(_TILE_X + 1, _TILE_Y, geographyType: CampaignMapGeographyType.Mountainous);
        await PaintTileAsync(_TILE_X - 1, _TILE_Y, biomeType: BiomeType.Ocean);
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1, SettlementTier.Village);

        await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReloadTileAtAsync(_TILE_X + 1, _TILE_Y)).OwnedByPlayerId, Is.EqualTo(_PLAYER_ID), "A mountain inside a border is yours.");
            Assert.That((await ReloadTileAtAsync(_TILE_X - 1, _TILE_Y)).OwnedByPlayerId, Is.EqualTo(_PLAYER_ID), "So is the sea beside a coastal village.");
        }
    }

    [Test, Description("A village's radius passes over the Void, a rival's ground and a tile a rival occupies, so a hemmed-in village simply gets a smaller territory.")]
    public async Task ShouldSkipGroundItCannotTakeInsideTheRadiusAsync()
    {
        await SeedCatalogueAsync();
        await PaintTileAsync(_TILE_X + 1, _TILE_Y, biomeType: BiomeType.Void);
        await PaintTileAsync(_TILE_X - 1, _TILE_Y, ownedByPlayerId: _OTHER_PLAYER_ID);
        await PaintTileAsync(_TILE_X, _TILE_Y + 1, occupiedByPlayerId: _OTHER_PLAYER_ID);
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1, SettlementTier.Village);

        await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReloadTileAtAsync(_TILE_X + 1, _TILE_Y)).OwnedByPlayerId, Is.Null, "Nothing can ever own the Void.");
            Assert.That((await ReloadTileAtAsync(_TILE_X - 1, _TILE_Y)).OwnedByPlayerId, Is.EqualTo(_OTHER_PLAYER_ID), "Ownership is exclusive and earned.");
            Assert.That((await ReloadTileAtAsync(_TILE_X, _TILE_Y + 1)).OwnedByPlayerId, Is.Null, "A rival standing on the ground holds it.");
            Assert.That((await ReloadTileAsync()).OwnedByPlayerId, Is.EqualTo(_PLAYER_ID), "What it can take, it still takes.");
        }
    }

    [Test, Description("Taking ownership deletes every rival claim on the ground, because a claim and ownership never coexist on one tile.")]
    public async Task ShouldExtinguishRivalClaimsInsideTheRadiusAsync()
    {
        await SeedCatalogueAsync();
        await SeedClaimAsync(_TILE_X + 1, _TILE_Y, _OTHER_PLAYER_ID);
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1, SettlementTier.Village);

        await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReloadClaimsAsync(), Is.Empty, "The rival's claim is gone.");
            Assert.That((await ReloadTileAtAsync(_TILE_X + 1, _TILE_Y)).HasClaims, Is.False, "And the flag moved in the same save, so the map read never sees the two disagree.");
            Assert.That((await ReloadTileAtAsync(_TILE_X + 1, _TILE_Y)).OwnedByPlayerId, Is.EqualTo(_PLAYER_ID));
        }
    }

    [Test, Description("A kind authored to assert a claim writes claim rows rather than stamping an owner, which is the seam the scout's marker will plug into.")]
    public async Task ShouldWriteClaimRowsForAKindThatAssertsAClaimAsync()
    {
        await SeedCatalogueAsync();
        await SetAssertionAsync(_ONE_TURN_STRUCTURE_ID, StructureAssertion.Claim);
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);

        await _process.ProcessAsync(Context());

        CampaignMap tile = await ReloadTileAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tile.OwnedByPlayerId, Is.Null, "A claim is not ownership.");
            Assert.That(tile.HasClaims, Is.True);
            Assert.That(await ReloadClaimsAsync(), Is.EquivalentTo([(_TILE_ID, _PLAYER_ID)]));
        }
    }

    [Test, Description("Two settlements finishing in one turn with overlapping territory both land, rather than the second colliding with the first in the change tracker.")]
    public async Task ShouldWriteBothOverlappingSettlementsInOneTurnAsync()
    {
        await SeedCatalogueAsync();

        // Two one-turn settlements two tiles apart, so their radii share the column between them.
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedStructureAsync(id: 2, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0, campaignMapTileId: IdOf(_TILE_X + 2, _TILE_Y));
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1, SettlementTier.Village);
        await SeedSettlementAsync(settlementId: 51, structureInstanceId: 2, SettlementTier.Village, name: "Eastmarch");

        string failure = await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(failure, Is.Empty);
            Assert.That((await ReloadTileAsync()).OwnedByPlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That((await ReloadTileAtAsync(_TILE_X + 2, _TILE_Y)).OwnedByPlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That((await ReloadTileAtAsync(_TILE_X + 1, _TILE_Y)).OwnedByPlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That((await ReloadTileAtAsync(_TILE_X + 1, _TILE_Y)).OwnedBySettlementId, Is.EqualTo(50), "The shared column belongs to whichever settlement took it first.");
        }
    }

    [Test, Description("A village planted beside one of its owner's own villages wraps around it, forfeiting the overlap rather than taking ground from its neighbour.")]
    public async Task ShouldForfeitGroundAlreadyHeldByTheOwnersOtherSettlementAsync()
    {
        await SeedCatalogueAsync();
        await SeedSettlementAsync(settlementId: 49, structureInstanceId: 9, SettlementTier.Village, name: "Oldhold");
        await PaintTileAsync(_TILE_X - 1, _TILE_Y, ownedByPlayerId: _PLAYER_ID, ownedBySettlementId: 49);
        await PaintTileAsync(_TILE_X - 1, _TILE_Y + 1, ownedByPlayerId: _PLAYER_ID, ownedBySettlementId: 49);
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1, SettlementTier.Village);

        await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReloadTileAtAsync(_TILE_X - 1, _TILE_Y)).OwnedBySettlementId, Is.EqualTo(49), "The older village keeps its ground.");
            Assert.That((await ReloadTileAtAsync(_TILE_X - 1, _TILE_Y + 1)).OwnedBySettlementId, Is.EqualTo(49));
            Assert.That((await ReloadTileAtAsync(_TILE_X + 1, _TILE_Y)).OwnedBySettlementId, Is.EqualTo(50), "The new village still takes the free ground around it.");
            Assert.That((await ReloadTileAsync()).OwnedBySettlementId, Is.EqualTo(50));
        }
    }

    [Test, Description("Owned land carrying no settlement is taken into a completing village, because forfeiture only protects another settlement's ground.")]
    public async Task ShouldTakeOwnedGroundThatCarriesNoSettlementAsync()
    {
        await SeedCatalogueAsync();
        await PaintTileAsync(_TILE_X - 1, _TILE_Y, ownedByPlayerId: _PLAYER_ID);
        await SeedStructureAsync(id: 1, structureId: _ONE_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1, SettlementTier.Village);

        await _process.ProcessAsync(Context());

        Assert.That((await ReloadTileAtAsync(_TILE_X - 1, _TILE_Y)).OwnedBySettlementId, Is.EqualTo(50));
    }

    [Test, Description("A structure still under construction claims nothing, so a half-built village gives its owner no ground until it is finished.")]
    public async Task ShouldNotClaimTheTileWhileStillUnderConstructionAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedSettlementAsync(settlementId: 50, structureInstanceId: 1);

        await _process.ProcessAsync(Context());

        CampaignMap tile = await ReloadTileAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tile.OwnedByPlayerId, Is.Null);
            Assert.That(tile.OwnedBySettlementId, Is.Null);
        }
    }

    [Test, Description("Only the acting player's structures advance, because the process runs at the end of one player's turn and construction is paid for in that player's turns.")]
    public async Task ShouldAdvanceOnlyTheActingPlayersStructuresAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedStructureAsync(id: 2, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0, ownedByPlayerId: _OTHER_PLAYER_ID);

        await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN));
            Assert.That((await ReloadAsync(2)).BuildPointsProgress, Is.Zero, "Another player's construction is theirs to advance on their own turn.");
        }
    }

    [Test, Description("A finished, a razed and a battle-map structure are all left alone, so a turn does no work on anything that is not under construction on the campaign map.")]
    public async Task ShouldLeaveStructuresThatAreNotUnderConstructionAloneAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: _POINTS_PER_TURN * 2, completedOnTurnId: 3);
        await SeedStructureAsync(id: 2, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: _PART_BUILT, removedOnTurnId: 3);
        await SeedStructureAsync(id: 3, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: _PART_BUILT, battleMapTileId: 900);

        string summary = await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(summary, Is.Empty, "Nothing was under construction, so the turn reports nothing.");
            Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN * 2));
            Assert.That((await ReloadAsync(2)).BuildPointsProgress, Is.EqualTo(_PART_BUILT));
            Assert.That((await ReloadAsync(3)).BuildPointsProgress, Is.EqualTo(_PART_BUILT));
        }
    }

    [Test, Description("One structure failing to advance does not stop the rest, because a single refusal must not cost the player the whole turn's construction.")]
    public async Task ShouldKeepAdvancingTheRestWhenOneStructureFailsAsync()
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0);
        await SeedStructureAsync(id: 2, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0);

        // Only the first structure's advance is refused.
        _lifecycleWriter
            .ProgressAsync(Arg.Any<AscendantEmpireContext>(), Arg.Is<StructureInstance>(s => s.Id == 1), Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ServiceResultBase.Fail("Refused for the test.")));

        string summary = await _process.ProcessAsync(Context());

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.Zero);
            Assert.That((await ReloadAsync(2)).BuildPointsProgress, Is.EqualTo(_POINTS_PER_TURN), "The second structure's turn is not lost to the first's refusal.");
            Assert.That(summary, Does.Contain("1 structure(s) could not be advanced"));
        }
    }

    [Test, Description("An end-of-turn context with no player or no open turn is refused outright, since advancing every player's construction would be worse than doing none.")]
    [TestCase(false, true, Description = "No Player Id.")]
    [TestCase(true, false, Description = "No Player Turn Id.")]
    public async Task ShouldRefuseAContextItCannotActOnAsync(bool hasPlayerId, bool hasPlayerTurnId)
    {
        await SeedCatalogueAsync();
        await SeedStructureAsync(id: 1, structureId: _TWO_TURN_STRUCTURE_ID, buildPointsProgress: 0);

        var context = hasPlayerId
            ? new TurnPipelineContextData(TurnPipelineType.EndCampaignTurn, _GAME_ID, _PLAYER_ID, _ROUND_NUMBER)
            {
                PlayerTurnId = hasPlayerTurnId ? _PLAYER_TURN_ID : null,
                SharedDbContext = OpenCallersContext()
            }
            : new TurnPipelineContextData(TurnPipelineType.EndCampaignTurn, _GAME_ID, _ROUND_NUMBER)
            {
                PlayerTurnId = hasPlayerTurnId ? _PLAYER_TURN_ID : null,
                SharedDbContext = OpenCallersContext()
            };

        string summary = await _process.ProcessAsync(context);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(summary, Is.Not.Empty, "A refusal reports why.");
            Assert.That((await ReloadAsync(1)).BuildPointsProgress, Is.Zero, "Nothing was advanced.");
        }
    }

    private TurnPipelineContextData Context()
    {
        return new TurnPipelineContextData(TurnPipelineType.EndCampaignTurn, _GAME_ID, _PLAYER_ID, _ROUND_NUMBER)
        {
            PlayerTurnId = _PLAYER_TURN_ID,
            SharedDbContext = OpenCallersContext()
        };
    }

    /// <summary>The three kinds the tests build, and the one tile they all stand on.</summary>
    private async Task SeedCatalogueAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Structures.AddRange(
            BuildStructureKind(_TWO_TURN_STRUCTURE_ID, "village", buildPointsRequired: _POINTS_PER_TURN * 2),
            BuildStructureKind(_ONE_TURN_STRUCTURE_ID, "camp", buildPointsRequired: _POINTS_PER_TURN),
            BuildStructureKind(_THREE_TURN_STRUCTURE_ID, "three-turn-thing", buildPointsRequired: _POINTS_PER_TURN * 3),
            BuildStructureKind(_NO_WORK_STRUCTURE_ID, "totem-pole", buildPointsRequired: 0),
            BuildStructureKind(_UNEVEN_STRUCTURE_ID, "uneven-thing", buildPointsRequired: _POINTS_PER_TURN * 5 / 2));

        // A tile needs a Biome and a Geography to exist at all. Mountainous and the water and Void biomes are seeded too, because a territory radius has to be able to
        // pass over ground nobody can own.
        var flat = new CampaignGeography
        {
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Name = "Flat",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = true,
            RelativeElevation = 0,
            MapEditorIcon = null,
            IsPaintableOnCampaignMap = true
        };

        var mountainous = new CampaignGeography
        {
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Mountainous,
            Name = "Mountainous",
            MovementCost = CampaignGeography.IMPASSABLE_MOVEMENT_COST,
            IsWater = false,
            IsTraversable = false,
            RelativeElevation = 3,
            MapEditorIcon = null,
            IsPaintableOnCampaignMap = true
        };

        var grassland = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Grassland,
            Name = "Grassland",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = true,
            MapEditorHtmlColor = "#7cb342"
        };

        var ocean = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Ocean,
            Name = "Ocean",
            MovementCost = 1m,
            IsWater = true,
            IsTraversable = true,
            MapEditorHtmlColor = "#1d64b8"
        };

        var theVoid = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Void,
            Name = "Void",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = false,
            MapEditorHtmlColor = "#000000"
        };

        // The builders' template: Power 1.0 and an allowance of 1.0 MP, so a builder's rate is simply its healthy count in thousands.
        context.UnitTemplates.Add(new UnitTemplate
        {
            Id = _BUILDER_TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1
        });

        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = _BUILDER_TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1,
            Power = _BUILDER_POWER_RAW,
            CampaignMovementPoints = _BUILDER_MOVEMENT_POINTS
        });

        context.CampaignGeographies.AddRange(flat, mountainous);
        context.CampaignBiomes.AddRange(grassland, ocean, theVoid);

        for (int y = 0; y < _MAP_HEIGHT; y++)
        {
            for (int x = 0; x < _MAP_WIDTH; x++)
            {
                context.CampaignMaps.Add(new CampaignMap
                {
                    CampaignMapId = IdOf(x, y),
                    GameId = _GAME_ID,
                    XCoord = x,
                    YCoord = y,
                    BiomeTypeId = grassland.BiomeTypeId,
                    CampaignMapGeographyTypeId = flat.CampaignMapGeographyTypeId,
                    Biome = grassland,
                    Geography = flat,
                    // The navigations the tile declares required but nothing here reads. Left unset rather than stood up, as the other in-memory tile fixtures do.
                    Game = null!,
                    FirstVisitor = null,
                    LastVisitor = null,
                    OwnedBy = null
                });
            }
        }

        await context.SaveChangesAsync();
    }

    /// <summary>The world-map id of a coordinate, by the same row-major arithmetic the geometry uses.</summary>
    private static int IdOf(int x, int y)
    {
        return _MAP_OFFSET_ID + x + (y * _MAP_WIDTH);
    }

    /// <summary>Repaints one already-seeded tile, for the ground a radius is supposed to take or pass over.</summary>
    private async Task PaintTileAsync(
        int x,
        int y,
        BiomeType? biomeType = null,
        CampaignMapGeographyType? geographyType = null,
        int? ownedByPlayerId = null,
        int? occupiedByPlayerId = null,
        int? ownedBySettlementId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        CampaignMap tile = await context.CampaignMaps.SingleAsync(t => t.CampaignMapId == IdOf(x, y));

        if (ownedBySettlementId is int settlement)
        {
            tile.OwnedBySettlementId = settlement;
        }

        if (biomeType is BiomeType biome)
        {
            tile.BiomeTypeId = biome;
        }

        if (geographyType is CampaignMapGeographyType geography)
        {
            tile.CampaignMapGeographyTypeId = geography;
        }

        if (ownedByPlayerId is int owner)
        {
            tile.OwnedByPlayerId = owner;
        }

        if (occupiedByPlayerId is int occupier)
        {
            tile.OccupiedByPlayerId = occupier;
        }

        await context.SaveChangesAsync();
    }

    /// <summary>Changes what a seeded kind asserts, for the claim branch no catalogue row takes today.</summary>
    private async Task SetAssertionAsync(int structureId, StructureAssertion asserts)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Structure kind = await context.Structures.SingleAsync(s => s.Id == structureId);
        kind.Asserts = asserts;

        await context.SaveChangesAsync();
    }

    /// <summary>Puts a claim row on a tile, and sets the flag the map read uses to decide whether to look for one.</summary>
    private async Task SeedClaimAsync(int x, int y, int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignMapClaims.Add(new CampaignMapClaim
        {
            CampaignMapId = IdOf(x, y),
            PlayerId = playerId,
            GameId = _GAME_ID
        });

        CampaignMap tile = await context.CampaignMaps.SingleAsync(t => t.CampaignMapId == IdOf(x, y));
        tile.HasClaims = true;

        await context.SaveChangesAsync();
    }

    private static Structure BuildStructureKind(int id, string code, long buildPointsRequired)
    {
        return new Structure
        {
            Id = id,
            Code = code,
            Name = code,
            RecordTypeId = (int)Domain.Enums.RecordType.Structure,
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = buildPointsRequired,
            SightRange = 1,
            SightDirection = Domain.Enums.Maps.DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = $"{code}.png",
            FullImagePath = $"{code}.png"
        };
    }

    private async Task SeedStructureAsync(
        int id,
        int structureId,
        long buildPointsProgress,
        int? ownedByPlayerId = null,
        long? buildPointsPerTurn = null,
        int? completedOnTurnId = null,
        int? removedOnTurnId = null,
        int? battleMapTileId = null,
        int? campaignMapTileId = null,
        bool withBuilder = true,
        int builderHealthy = _BUILDER_HEALTHY,
        int builderInjured = 0,
        long builderMovementRemaining = _BUILDER_MOVEMENT_POINTS)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.StructureInstances.Add(new StructureInstance
        {
            Id = id,
            GameId = _GAME_ID,
            CampaignMapTileId = campaignMapTileId ?? _TILE_ID,
            BattleMapTileId = battleMapTileId,
            StructureId = structureId,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = ownedByPlayerId ?? _PLAYER_ID,
            CreatedOnTurnId = 1,
            BuildPointsProgress = buildPointsProgress,
            BuildPointsPerTurn = buildPointsPerTurn ?? _POINTS_PER_TURN,
            CompletedOnTurnId = completedOnTurnId,
            RemovedOnTurnId = removedOnTurnId
        });

        if (withBuilder)
        {
            context.UnitInstances.Add(new UnitInstance
            {
                Id = BuilderIdOf(id),
                GameId = _GAME_ID,
                PlayerId = ownedByPlayerId ?? _PLAYER_ID,
                PopulationAssetId = _BUILDER_POPULATION_ASSET_ID,
                NationalityPlayerId = _BUILDER_NATIONALITY_PLAYER_ID,
                ControlledSinceRound = _BUILDER_CONTROLLED_SINCE_ROUND,
                HomeSettlementId = _BUILDER_HOME_SETTLEMENT_ID,
                CampaignMapTileId = campaignMapTileId ?? _TILE_ID,
                UnitTemplateId = _BUILDER_TEMPLATE_ID,
                InitialStrength = builderHealthy + builderInjured,
                HealthyCount = builderHealthy,
                InjuredCount = builderInjured,
                CampaignMovementRemaining = builderMovementRemaining,
                BuildingStructureInstanceId = id
            });
        }

        await context.SaveChangesAsync();
    }

    private static int BuilderIdOf(int structureInstanceId)
    {
        return _BUILDER_ID_OFFSET + structureInstanceId;
    }

    private async Task SeedSettlementAsync(int settlementId, int structureInstanceId, SettlementTier tier = SettlementTier.Village, string name = "Riverhold")
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Settlements.Add(new Settlement
        {
            Id = settlementId,
            GameId = _GAME_ID,
            StructureInstanceId = structureInstanceId,
            FoundingPlayerId = _PLAYER_ID,
            Name = name,
            Tier = tier,
            FoundedOnRoundNumber = _ROUND_NUMBER,
            FoundedOnTurnId = 1
        });

        await context.SaveChangesAsync();
    }

    private async Task<StructureInstance> ReloadAsync(int id)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.StructureInstances.AsNoTracking().SingleAsync(s => s.Id == id);
    }

    private async Task<CampaignMap> ReloadTileAsync()
    {
        return await ReloadTileAtAsync(_TILE_X, _TILE_Y);
    }

    private async Task<CampaignMap> ReloadTileAtAsync(int x, int y)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.CampaignMaps.AsNoTracking().SingleAsync(t => t.CampaignMapId == IdOf(x, y));
    }

    /// <summary>Every claim row in the Game, for the tests that pin what ownership does to a rival's claim.</summary>
    private async Task<IReadOnlyCollection<(int CampaignMapId, int PlayerId)>> ReloadClaimsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var claims = await context.CampaignMapClaims
            .AsNoTracking()
            .Select(claim => new { claim.CampaignMapId, claim.PlayerId })
            .ToListAsync();

        return [.. claims.Select(claim => (claim.CampaignMapId, claim.PlayerId))];
    }
}
