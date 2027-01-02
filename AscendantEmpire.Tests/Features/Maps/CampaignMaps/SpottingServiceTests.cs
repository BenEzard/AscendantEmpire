using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Helpers.Randomness;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.CampaignMaps;

/// <summary>
/// Tests for <see cref="SpottingService"/>: which enemy Forces each coalition rolls for, what a success writes, and what the start of a Round clears.
/// </summary>
/// <remarks>
/// <para>
/// In-memory tier for the Forces, the spotted rows and the conspicuous capability; the Observers come from a <see cref="FakeSightDataReader"/> over a
/// 10 x 8 Flat Grassland grid, and the field-of-view and witness services are the real ones over that fake.
/// </para>
/// <para>
/// Every success asserted here is a <b>conspicuous</b> Force, so no test depends on where a random draw happens to fall. Every failure is one nobody has in
/// Sight, for the same reason.
/// </para>
/// </remarks>
[TestFixture]
internal class SpottingServiceTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _ROUND = 5;
    private const int _PLAYER_TURN_ID = 40;
    private const int _TURN_SEQUENCE = 7;
    private const int _MOVER_PLAYER_ID = 1;
    private const int _WATCHER_PLAYER_ID = 2;
    private const int _PLAIN_TEMPLATE_ID = 10;
    private const int _CONSPICUOUS_TEMPLATE_ID = 11;
    private const int _COMMAND_ID = 30;

    private SightTerrainGrid _grid = null!;
    private FakeSightDataReader _reader = null!;
    private SpottingService _service = null!;

    [SetUp]
    public async Task SetUpAsync()
    {
        _grid = new SightTerrainGrid(new CampaignMapGeometry(CampaignMapOffsetId: 100, Width: 10, Height: 8, WrapsHorizontally: false, WrapsVertically: false));
        _reader = new FakeSightDataReader(_grid) { SightReach = 4 };

        ICoalitionResolver coalitionResolver = Substitute.For<ICoalitionResolver>();
        coalitionResolver.ResolveAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns(SoloCoalitions.From([_MOVER_PLAYER_ID, _WATCHER_PLAYER_ID]));

        IDbContextFactory<AscendantEmpireContext> unusedFactory = Substitute.For<IDbContextFactory<AscendantEmpireContext>>();
        var fieldOfViewService = new FieldOfViewService(NullLogger<FieldOfViewService>.Instance, unusedFactory, _reader, SightTestData.AllStrategies);
        var witnessService = new WitnessService(NullLogger<WitnessService>.Instance, unusedFactory, _reader, coalitionResolver, fieldOfViewService);

        _service = new SpottingService(NullLogger<SpottingService>.Instance, _reader, fieldOfViewService, witnessService, coalitionResolver);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.GameIndex.Add(new GameIndex
        {
            Id = _GAME_ID,
            GameName = "Spotting",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 99,
            BattleMapSize = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE,
            CampaignMapOffsetId = 100,
            MapWidth = 10,
            MapHeight = 8,
            HorizontalWrap = false,
            VerticalWrap = false
        });

        context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _MOVER_PLAYER_ID });
        context.CompiledUnitTemplateCapabilities.Add(new CompiledUnitTemplateCapability { CompiledUnitTemplateId = _CONSPICUOUS_TEMPLATE_ID, TagCode = CapabilityTagCodes.CONSPICUOUS, DisplayName = "Conspicuous" });

        await context.SaveChangesAsync();
    }

    [Test, Description("A conspicuous enemy Force in a Player's Sight is spotted by the start-of-Round roll, stamped with the Round and no Turn.")]
    public async Task ShouldSpotAConspicuousEnemyInSightAtRoundStartAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 2, y: 2, sightRange: 3));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 3, y: 2, _CONSPICUOUS_TEMPLATE_ID);

        await ReconcileAsync();

        PlayerSpottedForce row = (await RowsAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(row.PlayerId, Is.EqualTo(_WATCHER_PLAYER_ID));
            Assert.That(row.CommandId, Is.EqualTo(TestUnits.OwnCommandIdOf(1)));
            Assert.That(row.SpottedAtRound, Is.EqualTo(_ROUND));
            Assert.That(row.SpottedOnPlayerTurnId, Is.Null);
            Assert.That(row.SpottedAtTurnSequence, Is.Zero);
        }
    }

    [Test, Description("Running the start-of-Round pass again writes nothing new and keeps the first run's stamp, so a retried Round changes no result.")]
    public async Task ShouldWriteNothingNewWhenReconcileRunsTwiceAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 2, y: 2, sightRange: 3));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 3, y: 2, _CONSPICUOUS_TEMPLATE_ID);
        await AddForceAsync(id: 2, _MOVER_PLAYER_ID, x: 4, y: 3, _PLAIN_TEMPLATE_ID);

        await ReconcileAsync();
        List<PlayerSpottedForce> first = await RowsAsync();

        await ReconcileAsync();
        List<PlayerSpottedForce> second = await RowsAsync();

        Assert.That(second.Select(row => (row.Id, row.CommandId, row.SpottedAtRound)), Is.EquivalentTo(first.Select(row => (row.Id, row.CommandId, row.SpottedAtRound))));
    }

    [Test, Description("Both passes hand back the views they rolled with, a step's with the moved Unit at its destination, so other passes can share them.")]
    public async Task ShouldReturnTheViewsItRolledWithAsync([Values] bool isStep)
    {
        _reader.Observers.Add(SightTestData.Unit(id: 1, _MOVER_PLAYER_ID, x: 1, y: 1, sightRange: 1));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 1, y: 1, _PLAIN_TEMPLATE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var step = new SpottingStep(_GAME_ID, _MOVER_PLAYER_ID, _PLAYER_TURN_ID, _ROUND, _TURN_SEQUENCE, MovedCommandId: TestUnits.OwnCommandIdOf(1), new Coord(2, 1));

        ServiceResult<IReadOnlyCollection<ObserverFieldOfView>> result = isStep
            ? await _service.RollOnStepAsync(context, step)
            : await _service.ReconcileRoundAsync(context, _GAME_ID, _ROUND);

        Assert.That(result.SuccessValue!.Single().Observer.Location, Is.EqualTo(isStep ? new Coord(2, 1) : new Coord(1, 1)));
    }

    [Test, Description("A Player never rolls for their own Forces, however conspicuous: hiding is only ever from an enemy.")]
    public async Task ShouldNeverRollForAPlayersOwnForcesAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 2, y: 2, sightRange: 3));
        await AddForceAsync(id: 1, _WATCHER_PLAYER_ID, x: 3, y: 2, _CONSPICUOUS_TEMPLATE_ID);

        await ReconcileAsync();

        Assert.That(await RowsAsync(), Is.Empty);
    }

    [Test, Description("A conspicuous enemy beyond every Observer's Sight is not spotted, since only a Force in Sight is ever rolled for.")]
    public async Task ShouldIgnoreAnEnemyOutsideSightAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 0, y: 0, sightRange: 1));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 8, y: 6, _CONSPICUOUS_TEMPLATE_ID);

        await ReconcileAsync();

        Assert.That(await RowsAsync(), Is.Empty);
    }

    [Test, Description("A Force that has left every Sight of the Player is cleared at the start of the Round, so it must be spotted afresh if it comes back.")]
    public async Task ShouldClearAForceThatLeftSightAsync([Values(1, 3)] int unitCount)
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 0, y: 0, sightRange: 1));

        for (int id = 1; id <= unitCount; id++)
        {
            await AddForceAsync(id, _MOVER_PLAYER_ID, x: 8, y: 6, _PLAIN_TEMPLATE_ID, commandId: _COMMAND_ID);
        }

        await AddRowAsync(_WATCHER_PLAYER_ID, _COMMAND_ID, round: 2);

        await ReconcileAsync();

        Assert.That(await RowsAsync(), Is.Empty);
    }

    [Test, Description("A Force spotted earlier and still in Sight stays spotted with its original stamp, which is what decides who was spotted first.")]
    public async Task ShouldKeepASpottedForceStillInSightAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 2, y: 2, sightRange: 3));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 3, y: 2, _PLAIN_TEMPLATE_ID);
        await AddRowAsync(_WATCHER_PLAYER_ID, TestUnits.OwnCommandIdOf(1), round: 2);

        await ReconcileAsync();

        PlayerSpottedForce row = (await RowsAsync()).Single();

        Assert.That(row.SpottedAtRound, Is.EqualTo(2));
    }

    [Test, Description("A row for a Force that no longer exists is swept at the start of the Round.")]
    public async Task ShouldRemoveRowsForAForceThatNoLongerExistsAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 2, y: 2, sightRange: 3));
        await AddRowAsync(_WATCHER_PLAYER_ID, commandId: 77, round: 2);

        await ReconcileAsync();

        Assert.That(await RowsAsync(), Is.Empty);
    }

    [Test, Description("A Player in no coalition (eliminated, or gone) has their rows swept at the start of the Round, since nobody keeps them in Sight.")]
    public async Task ShouldRemoveRowsOfAPlayerInNoCoalitionAsync()
    {
        const int departedPlayerId = 3;
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 3, y: 2, _PLAIN_TEMPLATE_ID);
        await AddRowAsync(departedPlayerId, TestUnits.OwnCommandIdOf(1), round: 2);

        await ReconcileAsync();

        Assert.That(await RowsAsync(), Is.Empty);
    }

    [Test, Description("A Command is one Force: a conspicuous member spots the whole Command, in one row however many Units it has.")]
    public async Task ShouldSpotACommandAsOneForceAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 2, y: 2, sightRange: 3));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 3, y: 2, _PLAIN_TEMPLATE_ID, commandId: _COMMAND_ID);
        await AddForceAsync(id: 2, _MOVER_PLAYER_ID, x: 3, y: 2, _CONSPICUOUS_TEMPLATE_ID, commandId: _COMMAND_ID);

        await ReconcileAsync();

        Assert.That((await RowsAsync()).Single().CommandId, Is.EqualTo(_COMMAND_ID));
    }

    [Test, Description("A Player watching only from a Structure still spots a conspicuous Force stepping into view, stamped with the step's Turn and sequence.")]
    public async Task ShouldSpotAConspicuousMoverFromAWatchtowerAsync()
    {
        _reader.Observers.Add(SightTestData.Structure(id: 600, _WATCHER_PLAYER_ID, x: 5, y: 5, sightRange: 2));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 5, y: 4, _CONSPICUOUS_TEMPLATE_ID);

        await RollOnStepAsync(movedCommandId: TestUnits.OwnCommandIdOf(1), x: 5, y: 4);

        PlayerSpottedForce row = (await RowsAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(row.PlayerId, Is.EqualTo(_WATCHER_PLAYER_ID));
            Assert.That(row.CommandId, Is.EqualTo(TestUnits.OwnCommandIdOf(1)));
            Assert.That(row.SpottedAtRound, Is.EqualTo(_ROUND));
            Assert.That(row.SpottedOnPlayerTurnId, Is.EqualTo(_PLAYER_TURN_ID));
            Assert.That(row.SpottedAtTurnSequence, Is.EqualTo(_TURN_SEQUENCE));
        }
    }

    /// <remarks>
    /// The one test that leans on the seeded draw. It picks a troop count whose chance, watched by the tower, clears the draw only when the Force counts as
    /// having acted, so it fails both if the tower watches as anything but 50 troops at Structure Detection and if the step is rolled on the points the
    /// database held before the step was paid for.
    /// </remarks>
    [Test, Description("A Force rolled for on its first step is exposed as having acted, and a watchtower watches it as 50 troops at Structure Detection.")]
    public async Task ShouldRollAStepAsAnActionWatchedByATowerAsync()
    {
        const long startingPoints = 2_000;
        var tower = new SpottingWatcher(RecordType.Structure, HealthyTroops: null, SightingFidelityRules.STRUCTURE_DETECTION, Distance: 1, MovementModes.None);
        double draw = GameRandom.Create(99, RandomPurpose.Spotting, _ROUND, _WATCHER_PLAYER_ID, (long)RecordType.Command, TestUnits.OwnCommandIdOf(1)).NextDouble();

        int troops = Enumerable.Range(1, 2_000).FirstOrDefault(count => ChanceFor(count, tookNoActions: false) > draw && ChanceFor(count, tookNoActions: true) <= draw);

        Assume.That(troops, Is.GreaterThan(0), "Some troop count must separate acting from taking no actions at this draw.");

        _reader.Observers.Add(SightTestData.Structure(id: 600, _WATCHER_PLAYER_ID, x: 5, y: 5, sightRange: 2));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 5, y: 3, _PLAIN_TEMPLATE_ID, troops: troops, movementPoints: startingPoints);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            // Paid for in memory and not yet saved, exactly as StepForceHandler leaves it when it rolls.
            UnitInstance mover = await context.UnitInstances.SingleAsync(unit => unit.Id == 1);
            mover.CampaignMovementRemaining = startingPoints - 1_000;

            var step = new SpottingStep(_GAME_ID, _MOVER_PLAYER_ID, _PLAYER_TURN_ID, _ROUND, _TURN_SEQUENCE, MovedCommandId: TestUnits.OwnCommandIdOf(1), new Coord(5, 4));
            ServiceResultBase result = await _service.RollOnStepAsync(context, step);

            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

            await context.SaveChangesAsync();
        }

        Assert.That((await RowsAsync()).Select(row => row.PlayerId), Is.EqualTo(new[] { _WATCHER_PLAYER_ID }));

        double ChanceFor(int count, bool tookNoActions)
        {
            var subject = new SpottingSubject(TestUnits.OwnCommandIdOf(1), BiomeType.Grassland, CampaignMapGeographyType.Flat, [new SpottingUnit(count, 0, TotalVisibility: 0, IsConspicuous: false, tookNoActions)], MovementModes.Normal);

            return SpottingRules.ChanceOfBeingSpotted(subject, [tower]);
        }
    }

    [Test, Description("Both rolls see a Force as Unafraid when that is its mode, when it acted in it earlier in the Turn, and when it is building, and a hidden Force gives no such certainty.")]
    public async Task ShouldRollWithEveryModeTheForceCountsAsBeingInAsync([Values] bool onStep, [Values] bool isCurrentMode, [Values] bool hasActedInIt, [Values] bool isBuilding)
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 5, y: 5, sightRange: 2) with { HealthyTroops = 1, Detection = 1 });
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 5, y: 4, _PLAIN_TEMPLATE_ID, troops: 1);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            UnitInstance unit = await context.UnitInstances.Include(unit => unit.Command).SingleAsync(unit => unit.Id == 1);
            unit.BuildingStructureInstanceId = isBuilding ? 1 : null;
            unit.Command.MovementMode = isCurrentMode ? MovementMode.Unafraid : MovementMode.Stealth;
            unit.Command.ActedMovementModes = hasActedInIt ? MovementModes.Unafraid : MovementModes.None;
            await context.SaveChangesAsync();
        }

        await (onStep ? RollOnStepAsync(TestUnits.OwnCommandIdOf(1), x: 5, y: 4) : ReconcileAsync());

        Assert.That(await RowsAsync(), Has.Count.EqualTo(isCurrentMode || hasActedInIt || isBuilding ? 1 : 0));
    }

    /// <remarks>Picks a troop count the watcher spots at full Detection and misses at half, so it fails if either roll ignores the watcher's modes.</remarks>
    [Test, Description("An Observer that has Forced Marched watches with half its Detection in both rolls.")]
    public async Task ShouldWatchWithTheDetectionOfTheObserversModesAsync([Values] bool onStep, [Values] bool hasForcedMarched)
    {
        SightObserver observer = SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 5, y: 5, sightRange: 2) with { MovementModes = MovementModes.Normal };
        double draw = GameRandom.Create(99, RandomPurpose.Spotting, _ROUND, _WATCHER_PLAYER_ID, (long)RecordType.Command, TestUnits.OwnCommandIdOf(1)).NextDouble();

        int troops = Enumerable.Range(1, 2_000).FirstOrDefault(count => ChanceFor(count, MovementModes.Normal) > draw && ChanceFor(count, MovementModes.ForcedMarch) <= draw);

        Assume.That(troops, Is.GreaterThan(0), "Some troop count must separate full Detection from half at this draw.");

        _reader.Observers.Add(hasForcedMarched ? observer with { MovementModes = MovementModes.Normal | MovementModes.ForcedMarch } : observer);
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 5, y: 4, _PLAIN_TEMPLATE_ID, troops: troops);

        await (onStep ? RollOnStepAsync(TestUnits.OwnCommandIdOf(1), x: 5, y: 4) : ReconcileAsync());

        Assert.That(await RowsAsync(), Has.Count.EqualTo(hasForcedMarched ? 0 : 1));

        double ChanceFor(int count, MovementModes watcherModes)
        {
            var subject = new SpottingSubject(TestUnits.OwnCommandIdOf(1), BiomeType.Grassland, CampaignMapGeographyType.Flat, [new SpottingUnit(count, 0, TotalVisibility: 0, IsConspicuous: false, TookNoActions: false)], MovementModes.Normal);

            return SpottingRules.ChanceOfBeingSpotted(subject, [new SpottingWatcher(RecordType.Unit, observer.HealthyTroops, observer.Detection, Distance: 1, watcherModes)]);
        }
    }

    [Test, Description("The start-of-Round pass reads template traits once for every Force in Sight, so its cost does not grow a read per hidden Force.")]
    public async Task ShouldReadTheSameAmountWhateverTheNumberOfForcesInSightAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 500, _WATCHER_PLAYER_ID, x: 2, y: 2, sightRange: 3));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 3, y: 2, _PLAIN_TEMPLATE_ID);

        await ReconcileAsync();
        int readsForOne = _reader.ReadCount;

        await AddForceAsync(id: 2, _MOVER_PLAYER_ID, x: 4, y: 2, _PLAIN_TEMPLATE_ID);
        await AddForceAsync(id: 3, _MOVER_PLAYER_ID, x: 2, y: 4, _CONSPICUOUS_TEMPLATE_ID);
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.PlayerSpottedForces.RemoveRange(context.PlayerSpottedForces);
            await context.SaveChangesAsync();
        }

        await ReconcileAsync();

        Assert.That(_reader.ReadCount - readsForOne, Is.EqualTo(readsForOne));
    }

    [Test, Description("A step that brings a conspicuous enemy into the acting Player's own Sight spots it there and then, rather than leaving it hidden until next Round.")]
    public async Task ShouldSpotAConspicuousEnemyTheMoverBringsIntoSightAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 1, _MOVER_PLAYER_ID, x: 5, y: 4, sightRange: 2));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 5, y: 4, _PLAIN_TEMPLATE_ID);
        await AddForceAsync(id: 2, _WATCHER_PLAYER_ID, x: 6, y: 5, _CONSPICUOUS_TEMPLATE_ID);

        await RollOnStepAsync(movedCommandId: TestUnits.OwnCommandIdOf(1), x: 5, y: 4);

        PlayerSpottedForce row = (await RowsAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(row.PlayerId, Is.EqualTo(_MOVER_PLAYER_ID));
            Assert.That(row.CommandId, Is.EqualTo(TestUnits.OwnCommandIdOf(2)));
            Assert.That(row.SpottedOnPlayerTurnId, Is.EqualTo(_PLAYER_TURN_ID));
        }
    }

    [Test, Description("Every Unit of a stepping Command watches from the destination, though none has been saved there, so an enemy only one of them can see from it is spotted.")]
    public async Task ShouldWatchFromTheDestinationWithEveryUnitOfACommandAsync()
    {
        _reader.Observers.Add(SightTestData.Unit(id: 1, _MOVER_PLAYER_ID, x: 1, y: 1, sightRange: 0));
        _reader.Observers.Add(SightTestData.Unit(id: 2, _MOVER_PLAYER_ID, x: 1, y: 1, sightRange: 2));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 1, y: 1, _PLAIN_TEMPLATE_ID, commandId: _COMMAND_ID);
        await AddForceAsync(id: 2, _MOVER_PLAYER_ID, x: 1, y: 1, _PLAIN_TEMPLATE_ID, commandId: _COMMAND_ID);
        await AddForceAsync(id: 3, _WATCHER_PLAYER_ID, x: 6, y: 5, _CONSPICUOUS_TEMPLATE_ID);

        await RollOnStepAsync(movedCommandId: _COMMAND_ID, x: 5, y: 4);

        Assert.That((await RowsAsync()).Single().CommandId, Is.EqualTo(TestUnits.OwnCommandIdOf(3)));
    }

    [Test, Description("A Force already spotted is not rolled for again on a step, so its original stamp survives.")]
    public async Task ShouldNotRerollAForceAlreadySpottedAsync()
    {
        _reader.Observers.Add(SightTestData.Structure(id: 600, _WATCHER_PLAYER_ID, x: 5, y: 5, sightRange: 2));
        await AddForceAsync(id: 1, _MOVER_PLAYER_ID, x: 5, y: 4, _CONSPICUOUS_TEMPLATE_ID);
        await AddRowAsync(_WATCHER_PLAYER_ID, TestUnits.OwnCommandIdOf(1), round: 3);

        await RollOnStepAsync(movedCommandId: TestUnits.OwnCommandIdOf(1), x: 5, y: 4);

        PlayerSpottedForce row = (await RowsAsync()).Single();

        Assert.That(row.SpottedAtRound, Is.EqualTo(3));
    }

    [Test, Description("Every Force a split leaves is spotted by whoever had spotted the original, with the same stamp and answer, so splitting never hides anybody.")]
    public async Task ShouldCopySpottingToEveryForceASplitLeavesAsync()
    {
        const int thirdPlayerId = 3;

        await using (AscendantEmpireContext arrange = await DbFactory.CreateDbContextAsync())
        {
            arrange.PlayerSpottedForces.AddRange(
                new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = _WATCHER_PLAYER_ID, CommandId = 5, SpottedAtRound = 3, SpottedOnPlayerTurnId = 40, SpottedAtTurnSequence = 7, AnsweredAtRound = 4 },
                new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = thirdPlayerId, CommandId = 5, SpottedAtRound = 2 });

            await arrange.SaveChangesAsync();
        }

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await _service.CopySpottingAsync(context, _GAME_ID, originalCommandId: 5, resultingCommandIds: [5, 6, 9]);

            await context.SaveChangesAsync();
        }

        (int PlayerId, int Round, int? TurnId, int Sequence, int? Answered)[] expected = [(_WATCHER_PLAYER_ID, 3, 40, 7, 4), (thirdPlayerId, 2, null, 0, null)];
        List<PlayerSpottedForce> rows = await RowsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows, Has.Count.EqualTo(6));
            Assert.That(StampsOf(commandId: 5), Is.EquivalentTo(expected));
            Assert.That(StampsOf(commandId: 6), Is.EquivalentTo(expected));
            Assert.That(StampsOf(commandId: 9), Is.EquivalentTo(expected));
        }

        IEnumerable<(int, int, int?, int, int?)> StampsOf(int commandId)
        {
            return rows.Where(row => row.CommandId == commandId).Select(row => (row.PlayerId, row.SpottedAtRound, row.SpottedOnPlayerTurnId, row.SpottedAtTurnSequence, row.AnsweredAtRound));
        }
    }

    private async Task ReconcileAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _service.ReconcileRoundAsync(context, _GAME_ID, _ROUND);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await context.SaveChangesAsync();
    }

    private async Task RollOnStepAsync(int movedCommandId, int x, int y)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var step = new SpottingStep(_GAME_ID, _MOVER_PLAYER_ID, _PLAYER_TURN_ID, _ROUND, _TURN_SEQUENCE, MovedCommandId: movedCommandId, new Coord(x, y));

        ServiceResultBase result = await _service.RollOnStepAsync(context, step);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await context.SaveChangesAsync();
    }

    private async Task AddForceAsync(int id, int playerId, int x, int y, int templateId, int? commandId = null, int troops = 100, long movementPoints = 0)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance unit = new()
        {
            Id = id,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = _grid.IdOf(x, y),
            UnitTemplateId = templateId,
            InitialStrength = troops,
            HealthyCount = troops,
            CampaignMovementRemaining = movementPoints,
            CampaignMovementAtTurnStart = movementPoints
        };

        context.UnitInstances.Add(TestUnits.WithCommand(unit, commandId));
        await context.SaveChangesAsync();
    }

    private async Task AddRowAsync(int playerId, int commandId, int round)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerSpottedForces.Add(new PlayerSpottedForce
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            CommandId = commandId,
            SpottedAtRound = round
        });

        await context.SaveChangesAsync();
    }

    private async Task<List<PlayerSpottedForce>> RowsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerSpottedForces.AsNoTracking().ToListAsync();
    }
}
