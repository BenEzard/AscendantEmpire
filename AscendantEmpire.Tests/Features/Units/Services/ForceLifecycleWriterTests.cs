using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Units.Services;

/// <summary>
/// Tests for <see cref="ForceLifecycleWriter"/>: that every change it makes to a Force comes with its history row, and that it makes no change it cannot record.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. A move and a destroy only stage changes on the caller's context, and a create with no Turn is one ordinary save, so none of these paths needs anything the in-memory
/// provider lacks. The sequence allocator is substituted, since allocation is raw SQL and is covered by the Player Turn fixtures.
/// </para>
/// <para>
/// A create <i>with</i> a Turn opens a transaction, which the in-memory provider cannot do, and the table's check constraint needs a real database to bite. Both are covered in
/// <see cref="ForceLifecycleWriterPersistenceTests"/>.
/// </para>
/// </remarks>
[TestFixture]
internal class ForceLifecycleWriterTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _TEMPLATE_ID = 3;
    private const int _FORCE_ID = 4;
    private const int _COMMAND_ID = 40;
    private const int _START_TILE_ID = 100;
    private const int _DESTINATION_TILE_ID = 101;
    private const int _PLAYER_TURN_ID = 5;

    /// <summary>Deliberately not 1, so a row stamped with a default would not pass by coincidence.</summary>
    private const int _TURN_SEQUENCE = 9;

    /// <summary>The catalogue is not seeded here, and nothing asserted reads the Asset, so a bare id stands in on a cargo balance.</summary>
    private const int _ANY_ASSET_ID = 1;

    private IPlayerTurnService _playerTurnService = null!;
    private ForceLifecycleWriter _writer = null!;

    [SetUp]
    public void SetUpWriter()
    {
        _playerTurnService = Substitute.For<IPlayerTurnService>();

        // The Turn is open by default and hands out one number.
        _playerTurnService.AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), _PLAYER_TURN_ID, 1, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<TurnSequenceBlock>.Succeed(new TurnSequenceBlock(_TURN_SEQUENCE, _TURN_SEQUENCE)));

        _writer = new ForceLifecycleWriter(
            NullLogger<ForceLifecycleWriter>.Instance,
            _playerTurnService,
            new AssetBankProvisioningService(
                NullLogger<AssetBankProvisioningService>.Instance,
                new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance)));
    }

    [Test, Description("A move stages the new tile and its Moved row without saving, so the caller's one save commits both or neither.")]
    public async Task ShouldStageTheNewTileAndItsMovedRowForTheCallersSaveAsync()
    {
        await SeedForceAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(f => f.Id == _FORCE_ID);

        ServiceResultBase result = await _writer.MoveAsync(context, [force], _DESTINATION_TILE_ID, _PLAYER_TURN_ID);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
        Assert.That(await ReloadForceAsync(), Has.Property(nameof(UnitInstance.CampaignMapTileId)).EqualTo(_START_TILE_ID), "Nothing is saved until the caller saves.");

        await context.SaveChangesAsync();

        MovementHistory row = (await LoadHistoryAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReloadForceAsync()).CampaignMapTileId, Is.EqualTo(_DESTINATION_TILE_ID));
            Assert.That(row.EventType, Is.EqualTo(ForceHistoryEventType.Moved));
            Assert.That(row.UnitInstanceId, Is.EqualTo(_FORCE_ID));
            Assert.That(row.FromCampaignMapTileId, Is.EqualTo(_START_TILE_ID));
            Assert.That(row.CampaignMapTileId, Is.EqualTo(_DESTINATION_TILE_ID));
            Assert.That(row.PlayerTurnId, Is.EqualTo(_PLAYER_TURN_ID));
            Assert.That(row.TurnSequence, Is.EqualTo(_TURN_SEQUENCE));
            Assert.That(row.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(row.UnitTemplateId, Is.EqualTo(_TEMPLATE_ID));
            Assert.That(row.GameId, Is.EqualTo(_GAME_ID));
        }
    }

    [Test, Description("A move hands back the sequence its row was stamped with, so whatever else the step records can be placed at the same moment.")]
    public async Task ShouldReturnTheMovesTurnSequenceAsync()
    {
        await SeedForceAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(f => f.Id == _FORCE_ID);

        ServiceResult<int> result = await _writer.MoveAsync(context, [force], _DESTINATION_TILE_ID, _PLAYER_TURN_ID);

        Assert.That(result.SuccessValue, Is.EqualTo(_TURN_SEQUENCE));
    }

    [Test, Description("A move whose sequence cannot be allocated stages nothing, so a caller that saves anyway still moves nothing.")]
    public async Task ShouldStageNothingWhenAMoveCannotBeRecordedAsync()
    {
        await SeedForceAsync();
        GivenTheTurnCannotAllocate();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(f => f.Id == _FORCE_ID);

        ServiceResultBase result = await _writer.MoveAsync(context, [force], _DESTINATION_TILE_ID, _PLAYER_TURN_ID);

        await context.SaveChangesAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That((await ReloadForceAsync()).CampaignMapTileId, Is.EqualTo(_START_TILE_ID));
            Assert.That(await LoadHistoryAsync(), Is.Empty);
        }
    }

    [Test, Description("A Force the context is not tracking is refused, because setting its tile would change an object the caller's save never looks at.")]
    public async Task ShouldRefuseToMoveAForceTheContextIsNotTrackingAsync()
    {
        await SeedForceAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance detachedForce = await context.UnitInstances.AsNoTracking().SingleAsync(f => f.Id == _FORCE_ID);

        ServiceResultBase result = await _writer.MoveAsync(context, [detachedForce], _DESTINATION_TILE_ID, _PLAYER_TURN_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Single(), Does.Contain("Detached"));
            await _playerTurnService.DidNotReceive().AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("A move onto the tile a Force already stands on is refused, since a row with matching tiles would give the fold a step with no direction.")]
    public async Task ShouldRefuseAMoveOntoTheTileTheForceAlreadyStandsOnAsync()
    {
        await SeedForceAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(f => f.Id == _FORCE_ID);

        ServiceResultBase result = await _writer.MoveAsync(context, [force], _START_TILE_ID, _PLAYER_TURN_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(context.ChangeTracker.Entries<MovementHistory>(), Is.Empty);
        }
    }

    [Test, Description("Forces placed outside any Turn are saved with no history rows, since nobody could have watched them appear and there is no Turn to stamp.")]
    public async Task ShouldPlaceForcesWithoutRowsWhenThereIsNoTurnAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance[] forces = [NewForce(), NewForce()];

        ServiceResultBase result = await _writer.CreateAsync(context, forces, playerTurnId: null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(forces.Select(f => f.Id), Has.All.GreaterThan(0), "Create saves, so both Forces have been given their ids.");
            Assert.That(await LoadHistoryAsync(), Is.Empty);
            await _playerTurnService.DidNotReceive().AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("A creation whose sequence cannot be allocated writes nothing, so no Force comes into existence unrecorded during a Turn.")]
    public async Task ShouldCreateNothingWhenACreationCannotBeRecordedAsync()
    {
        GivenTheTurnCannotAllocate();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _writer.CreateAsync(context, [NewForce()], _PLAYER_TURN_ID);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(await verify.UnitInstances.AnyAsync(), Is.False);
            Assert.That(await LoadHistoryAsync(), Is.Empty);
        }
    }

    [Test, Description("A Force that already has an id exists in the database, so creating it again is refused before anything is written.")]
    public async Task ShouldRefuseToCreateAForceThatAlreadyHasAnIdAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance existingForce = NewForce();
        existingForce.Id = _FORCE_ID;

        ServiceResultBase result = await _writer.CreateAsync(context, [existingForce], playerTurnId: null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(context.ChangeTracker.Entries(), Is.Empty);
        }
    }

    [Test, Description("A Unit may join a Command that is already saved, naming it only by id, or bring a new one that has no id yet.")]
    public async Task ShouldCreateAUnitInASavedOrANewCommandAsync([Values] bool isCommandSaved)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int? savedCommandId = null;

        if (isCommandSaved)
        {
            Command command = new() { GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _START_TILE_ID };
            context.Commands.Add(command);
            await context.SaveChangesAsync();
            savedCommandId = command.Id;
        }

        UnitInstance force = TestUnits.WithCommand(NewUnitWithoutACommand(), savedCommandId);

        ServiceResultBase result = await _writer.CreateAsync(context, [force], playerTurnId: null);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That((await verify.UnitInstances.SingleAsync()).CommandId, Is.EqualTo((await verify.Commands.SingleAsync()).Id));
        }
    }

    [Test, Description("A destroyed Force is deleted, and its Destroyed row keeps the Force's id so the fold can still follow a path that ended in death.")]
    public async Task ShouldRecordADestroyedRowAndDeleteTheForceAsync()
    {
        await SeedForceAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(f => f.Id == _FORCE_ID);

        ServiceResultBase result = await _writer.DestroyAsync(context, force, _PLAYER_TURN_ID);

        await context.SaveChangesAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        MovementHistory row = (await LoadHistoryAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(await verify.UnitInstances.AnyAsync(f => f.Id == _FORCE_ID), Is.False, "Destruction is a hard delete.");
            Assert.That(row.EventType, Is.EqualTo(ForceHistoryEventType.Destroyed));
            Assert.That(row.UnitInstanceId, Is.EqualTo(_FORCE_ID));
            Assert.That(row.FromCampaignMapTileId, Is.Null);
            Assert.That(row.CampaignMapTileId, Is.EqualTo(_START_TILE_ID), "The Force died where it stood.");
            Assert.That(row.PlayerId, Is.EqualTo(_PLAYER_ID), "The owner is copied, so the row still says whose Force it was.");
            Assert.That(row.UnitTemplateId, Is.EqualTo(_TEMPLATE_ID));
            Assert.That(row.TurnSequence, Is.EqualTo(_TURN_SEQUENCE));
        }
    }

    [Test, Description("A destroyed Unit's row keeps its Command, which is how the fold finds the players who had spotted it.")]
    public async Task ShouldRecordTheCommandOfADestroyedUnitAsync()
    {
        await SeedCommandAsync(unitCount: 1, troops: 100);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _writer.DestroyAsync(context, await context.UnitInstances.SingleAsync(), _PLAYER_TURN_ID);
        await context.SaveChangesAsync();

        Assert.That((await LoadHistoryAsync()).Single().CommandId, Is.EqualTo(_COMMAND_ID));
    }

    [Test, Description("An absorbed builder is deleted like a destroyed Force, but its row says Absorbed, which is what keeps it from being reported as a loss.")]
    public async Task ShouldRecordAnAbsorbedRowAndDeleteTheForceAsync()
    {
        await SeedForceAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(f => f.Id == _FORCE_ID);

        ServiceResultBase result = await _writer.AbsorbAsync(context, force, _PLAYER_TURN_ID);

        await context.SaveChangesAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        MovementHistory row = (await LoadHistoryAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(await verify.UnitInstances.AnyAsync(f => f.Id == _FORCE_ID), Is.False);
            Assert.That(row.EventType, Is.EqualTo(ForceHistoryEventType.Absorbed));
            Assert.That(row.UnitInstanceId, Is.EqualTo(_FORCE_ID));
            Assert.That(row.CampaignMapTileId, Is.EqualTo(_START_TILE_ID));
        }
    }

    [Test, Description("A destruction that cannot be recorded stages nothing, so the Force survives rather than vanishing from the intelligence record.")]
    public async Task ShouldKeepTheForceWhenItsDestructionCannotBeRecordedAsync()
    {
        await SeedForceAsync();
        GivenTheTurnCannotAllocate();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(f => f.Id == _FORCE_ID);

        ServiceResultBase result = await _writer.DestroyAsync(context, force, _PLAYER_TURN_ID);

        await context.SaveChangesAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(await verify.UnitInstances.AnyAsync(f => f.Id == _FORCE_ID), Is.True);
            Assert.That(await LoadHistoryAsync(), Is.Empty);
        }
    }

    [Test, Description("A destroyed Force takes its cargo with it, because there is no store on a campaign tile to leave a load in and the bank's key to the Unit would refuse the delete.")]
    public async Task ShouldDestroyAForcesCargoWithItAsync()
    {
        await SeedForceAsync();
        await SeedCargoAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(f => f.Id == _FORCE_ID);

        ServiceResultBase result = await _writer.DestroyAsync(context, force, _PLAYER_TURN_ID);

        await context.SaveChangesAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(await verify.AssetBanks.AnyAsync(), Is.False);
            Assert.That(await verify.AssetBankBalances.AnyAsync(), Is.False);
        }
    }

    [Test, Description("A Command lasts exactly as long as it has a Unit, however many leave in one save, and a Unit with no troops left still counts as one.")]
    public async Task ShouldDeleteTheCommandOnlyWhenNoUnitIsLeftInItAsync(
        [Values] bool isAbsorbed, [Values(1, 2)] int unitsRemoved, [Values(0, 1, 2)] int unitsLeft, [Values(0, 100)] int troopsLeft)
    {
        await SeedCommandAsync(unitsRemoved + unitsLeft, troopsLeft);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        foreach (UnitInstance unit in await context.UnitInstances.OrderBy(unit => unit.Id).Take(unitsRemoved).ToListAsync())
        {
            ServiceResultBase result = isAbsorbed
                ? await _writer.AbsorbAsync(context, unit, _PLAYER_TURN_ID)
                : await _writer.DestroyAsync(context, unit, _PLAYER_TURN_ID);

            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
        }

        await context.SaveChangesAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await verify.Commands.AnyAsync(), Is.EqualTo(unitsLeft > 0));
            Assert.That(await verify.UnitInstances.CountAsync(unit => unit.CommandId == _COMMAND_ID), Is.EqualTo(unitsLeft));
        }
    }

    [Test, Description("An officer dies with the last Unit they lead, directly or through juniors, and a spare one with the last soldiers of all. Settlers outlive every officer.")]
    public async Task ShouldRemoveTheOfficersLeftWithNobodyToLeadAsync([Values] bool isFirstLost, [Values] bool isSecondLost, [Values] bool areSettlersLost)
    {
        const int COMMANDER = 1;
        const int LEADS_FIRST = 2;
        const int LEADS_BOTH = 3;
        const int SPARE = 4;

        await SeedCommandAsync(unitCount: 3, troops: 100);
        (int first, int second, int settlers) = (_FORCE_ID, _FORCE_ID + 1, _FORCE_ID + 2);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.Tags.Add(new Tag { Id = 9, Code = "settler", DisplayName = "Settler", TagType = TagType.MilitaryOrganisationalGroup, LeadershipModel = LeadershipModel.Unled });
            AddTemplate(seed, _TEMPLATE_ID, organisationTagId: null);
            AddTemplate(seed, _TEMPLATE_ID + 1, organisationTagId: 9);
            (await seed.UnitInstances.SingleAsync(unit => unit.Id == settlers)).UnitTemplateId = _TEMPLATE_ID + 1;

            seed.CommandOfficers.AddRange(
                new CommandOfficer { Id = COMMANDER, CommandId = _COMMAND_ID },
                new CommandOfficer { Id = LEADS_FIRST, CommandId = _COMMAND_ID, SuperiorOfficerId = COMMANDER, Units = [new CommandOfficerUnit { UnitInstanceId = first, Troops = 50 }] },
                new CommandOfficer
                {
                    Id = LEADS_BOTH,
                    CommandId = _COMMAND_ID,
                    SuperiorOfficerId = COMMANDER,
                    Units = [new CommandOfficerUnit { UnitInstanceId = first, Troops = 50 }, new CommandOfficerUnit { UnitInstanceId = second, Troops = 100 }]
                },
                new CommandOfficer { Id = SPARE, CommandId = _COMMAND_ID, SuperiorOfficerId = COMMANDER });
            await seed.SaveChangesAsync();
        }

        int[] lostIds = [.. new[] { (first, isFirstLost), (second, isSecondLost), (settlers, areSettlersLost) }.Where(unit => unit.Item2).Select(unit => unit.Item1)];

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            foreach (UnitInstance unit in await context.UnitInstances.Where(unit => lostIds.Contains(unit.Id)).ToListAsync())
            {
                await _writer.DestroyAsync(context, unit, _PLAYER_TURN_ID);
            }

            await context.SaveChangesAsync();
        }

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        int[] expected = isFirstLost && isSecondLost ? [] : isFirstLost ? [COMMANDER, LEADS_BOTH, SPARE] : [COMMANDER, LEADS_FIRST, LEADS_BOTH, SPARE];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await verify.CommandOfficers.Select(officer => officer.Id).ToListAsync(), Is.EquivalentTo(expected));
            Assert.That(await verify.UnitInstances.AnyAsync(unit => unit.Id == settlers), Is.EqualTo(areSettlersLost == false));
        }
    }

    private static void AddTemplate(AscendantEmpireContext context, int templateId, int? organisationTagId)
    {
        context.UnitTemplates.Add(new UnitTemplate { Id = templateId, DisplayName = "Test", MapImagePath = "test.png", BodyComponentId = 1 });
        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate { UnitTemplateId = templateId, DisplayName = "Test", MapImagePath = "test.png", BodyComponentId = 1, OrganisationTagId = organisationTagId });
    }

    [TestCase(true, Description = "A Unit whose removal cannot be recorded keeps its Command and every order row, even when the caller saves anyway.")]
    [TestCase(false, Description = "A Unit whose cargo cannot be disposed of keeps its Command and every order row, even when the caller saves anyway.")]
    public async Task ShouldLeaveTheCommandAndItsOrdersWhenTheRemovalIsRefusedAsync(bool isRefusedByTheTurn)
    {
        await SeedCommandAsync(unitCount: 1, troops: 100);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.ForceOrders.Add(new ForceOrder
            {
                GameId = _GAME_ID,
                CommandId = _COMMAND_ID,
                MovementSteps = [new ForceOrderMovementStep { CampaignMapTileId = _DESTINATION_TILE_ID }],
                Participants = [new ForceOrderParticipant { UnitInstanceId = _FORCE_ID }]
            });

            await seed.SaveChangesAsync();
        }

        ForceLifecycleWriter writer = _writer;

        if (isRefusedByTheTurn)
        {
            GivenTheTurnCannotAllocate();
        }
        else
        {
            IAssetBankProvisioningService refusingProvisioning = Substitute.For<IAssetBankProvisioningService>();
            refusingProvisioning.RemoveForUnitAsync(Arg.Any<AscendantEmpireContext>(), _FORCE_ID, Arg.Any<CancellationToken>()).Returns(ServiceResultBase.Fail("Refused for the test."));

            writer = new ForceLifecycleWriter(NullLogger<ForceLifecycleWriter>.Instance, _playerTurnService, refusingProvisioning);
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await writer.DestroyAsync(context, await context.UnitInstances.SingleAsync(), _PLAYER_TURN_ID);

        await context.SaveChangesAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(await verify.UnitInstances.AnyAsync(unit => unit.CommandId == _COMMAND_ID), Is.True);
            Assert.That(await verify.Commands.AnyAsync(), Is.True);
            Assert.That(await verify.ForceOrders.AnyAsync(), Is.True);
            Assert.That(await verify.ForceOrderMovementSteps.AnyAsync(), Is.True);
            Assert.That(await verify.ForceOrderParticipants.AnyAsync(), Is.True);
            Assert.That(await LoadHistoryAsync(), Is.Empty, "A removal that did not happen is not recorded.");
        }
    }

    /// <summary>Saves a Command of Units with consecutive ids from <see cref="_FORCE_ID"/>.</summary>
    private async Task SeedCommandAsync(int unitCount, int troops)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _START_TILE_ID });

        for (int i = 0; i < unitCount; i++)
        {
            UnitInstance unit = NewUnitWithoutACommand();
            unit.Id = _FORCE_ID + i;
            unit.HealthyCount = troops;

            context.UnitInstances.Add(TestUnits.WithCommand(unit, _COMMAND_ID));
        }

        await context.SaveChangesAsync();
    }

    /// <summary>Makes the Turn refuse to allocate, as a Turn that has already been closed would.</summary>
    private void GivenTheTurnCannotAllocate()
    {
        _playerTurnService.AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), _PLAYER_TURN_ID, 1, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<TurnSequenceBlock>.Fail($"Player Turn Id {_PLAYER_TURN_ID} does not exist or has already ended."));
    }

    /// <summary>A new, unsaved Force on the start tile, in a new Command of its own.</summary>
    private static UnitInstance NewForce()
    {
        return TestUnits.WithCommand(NewUnitWithoutACommand());
    }

    /// <summary>A new, unsaved Unit, for the guard that refuses one and for tests that choose its id or Command themselves.</summary>
    private static UnitInstance NewUnitWithoutACommand()
    {
        return new UnitInstance
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            CampaignMapTileId = _START_TILE_ID,
            UnitTemplateId = _TEMPLATE_ID,
            InitialStrength = 100,
            HealthyCount = 100,
            InjuredCount = 0
        };
    }

    /// <summary>Saves the test Force on the start tile, as an existing row for the move and destroy tests to load.</summary>
    private async Task SeedForceAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance force = NewUnitWithoutACommand();
        force.Id = _FORCE_ID;

        context.UnitInstances.Add(TestUnits.WithCommand(force));
        await context.SaveChangesAsync();
    }

    /// <summary>Gives the test Force a cargo bank holding something, for the destruction that has to take both with it.</summary>
    /// <remarks>Written directly rather than through the provisioning service, which has its own fixture; what is pinned here is that the destroy path clears it.</remarks>
    private async Task SeedCargoAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var bank = new AssetBank
        {
            PlayerId = _PLAYER_ID,
            Kind = AssetBankKind.Unit,
            UnitInstanceId = _FORCE_ID,
            NetworkKey = Guid.NewGuid()
        };

        context.AssetBanks.Add(bank);
        await context.SaveChangesAsync();

        context.AssetBankBalances.Add(new AssetBankBalance
        {
            AssetBankId = bank.Id,
            AssetId = _ANY_ASSET_ID,
            Quantity = 1_000
        });

        await context.SaveChangesAsync();
    }

    private async Task<UnitInstance> ReloadForceAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.UnitInstances.SingleAsync(f => f.Id == _FORCE_ID);
    }

    private async Task<List<MovementHistory>> LoadHistoryAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.MovementHistory.OrderBy(row => row.Id).ToListAsync();
    }
}
