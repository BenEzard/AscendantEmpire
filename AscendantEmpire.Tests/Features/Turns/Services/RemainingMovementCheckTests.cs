using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions.Checks;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Tests.Features.Turns.Services;

/// <summary>
/// Tests how the campaign and battle movement checks word a Force that still has movement, which is what the notifications panel shows for it.
/// </summary>
/// <remarks>
/// In-memory: both checks are a single LINQ read that projects only scalars off <see cref="CompiledUnitTemplate"/>, never its damage profiles.
/// </remarks>
[TestFixture]
internal class RemainingMovementCheckTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _TILE_ID = 40;
    private const int _TEMPLATE_ID = 5;
    private const int _COMMAND_ID = 40;
    private const long _CAMPAIGN_MOVEMENT_POINTS = 1_000;
    private const long _BATTLEFIELD_MOVEMENT_POINTS = 3_000;

    [SetUp]
    public async Task SetUpFixture()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _TILE_ID });
        context.UnitTemplates.Add(new UnitTemplate
        {
            Id = _TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1
        });

        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = _TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1,
            OrganisationTag = new Tag { Code = "settler", DisplayName = "Settler", TagType = TagType.MilitaryOrganisationalGroup, LeadershipModel = LeadershipModel.Unled },
            CampaignMovementPoints = _CAMPAIGN_MOVEMENT_POINTS,
            BattlefieldMovementPoints = _BATTLEFIELD_MOVEMENT_POINTS
        });

        context.CampaignMaps.Add(new CampaignMap
        {
            CampaignMapId = _TILE_ID,
            GameId = _GAME_ID,
            XCoord = 3,
            YCoord = 4,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        });

        await context.SaveChangesAsync();
    }

    #region Helpers

    private async Task AddForceAsync(
        int id,
        long campaignMovementRemaining = 0,
        int? buildingStructureInstanceId = null,
        int healthyCount = 100,
        int injuredCount = 0,
        int? commandId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance unit = new()
        {
            Id = id,
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            CampaignMapTileId = _TILE_ID,
            UnitTemplateId = _TEMPLATE_ID,
            Name = "Alpha",
            InitialStrength = 100,
            HealthyCount = healthyCount,
            InjuredCount = injuredCount,
            CampaignMovementRemaining = campaignMovementRemaining,
            BuildingStructureInstanceId = buildingStructureInstanceId
        };

        context.UnitInstances.Add(TestUnits.WithCommand(unit, commandId));
        await context.SaveChangesAsync();
    }

    private static PossibleActionContext Context()
    {
        return new PossibleActionContext(_GAME_ID, _PLAYER_ID, currentRoundNumber: 1);
    }

    #endregion

    [Test, Description("A Force with campaign movement left is named for its template, not its own name, with what it has left out of its allowance.")]
    public async Task ShouldDescribeCampaignForceByTemplateAndMovement()
    {
        await AddForceAsync(7, campaignMovementRemaining: 500);

        PossibleAction action = (await new CampaignRemainingMovementCheck(DbFactory).EvaluateAsync(Context(), CancellationToken.None)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(action.Description, Is.EqualTo("Settler (0.5/1)"));
            Assert.That(action.Type, Is.EqualTo(PossibleActionType.ForceNeedsOrders));
            Assert.That(action.Id, Is.EqualTo(TestUnits.OwnCommandIdOf(7)));
            Assert.That(action.UnitTemplateId, Is.EqualTo(_TEMPLATE_ID));
            Assert.That(action.RecordTypeId, Is.EqualTo((int)RecordType.Command));
            Assert.That(action.XCoord, Is.EqualTo(3));
            Assert.That(action.YCoord, Is.EqualTo(4));
        });
    }

    [Test, Description("A Force building a settlement is left off the needs-orders list, because it has its orders until the building is done.")]
    public async Task ShouldLeaveABuilderOffTheList()
    {
        await AddForceAsync(7, campaignMovementRemaining: 1_000, buildingStructureInstanceId: 40);
        await AddForceAsync(8, campaignMovementRemaining: 1_000);

        IReadOnlyList<PossibleAction> actions = await new CampaignRemainingMovementCheck(DbFactory).EvaluateAsync(Context(), CancellationToken.None);

        Assert.That(actions.Select(action => action.Id), Is.EqualTo(new[] { TestUnits.OwnCommandIdOf(8) }));
    }

    [Test, Description("A Command is listed once, under its own id, with its total strength and the movement of the Unit that has least left.")]
    public async Task ShouldListACommandAsOneForce()
    {
        await AddForceAsync(7, campaignMovementRemaining: 1_000, healthyCount: 60, injuredCount: 15, commandId: _COMMAND_ID);
        await AddForceAsync(8, campaignMovementRemaining: 500, commandId: _COMMAND_ID);

        PossibleAction action = (await new CampaignRemainingMovementCheck(DbFactory).EvaluateAsync(Context(), CancellationToken.None)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(action.Id, Is.EqualTo(_COMMAND_ID));
            Assert.That(action.RecordTypeId, Is.EqualTo((int)RecordType.Command));
            Assert.That(action.Description, Is.EqualTo("Command (0.5/1)"));
            Assert.That(action.HealthyCount, Is.EqualTo(160));
            Assert.That(action.InjuredCount, Is.EqualTo(15));
            Assert.That(action.InitialStrength, Is.EqualTo(200));
        });
    }

    [Test, Description("A Command is named after the Units it has, so one holding only settlers still reads as Settler.")]
    public async Task ShouldNameACommandAfterItsUnits([Values(1, 2, 3)] int unitCount)
    {
        for (int id = 1; id <= unitCount; id++)
        {
            await AddForceAsync(id, campaignMovementRemaining: 1_000, commandId: _COMMAND_ID);
        }

        PossibleAction action = (await new CampaignRemainingMovementCheck(DbFactory).EvaluateAsync(Context(), CancellationToken.None)).Single();

        Assert.That(action.Description, Is.EqualTo($"{(unitCount == 1 ? "Settler" : "Command")} (1/1)"));
    }

    [Test, Description("A Command with a spent Unit is left off the needs-orders list, because it can step only while all of its Units can.")]
    public async Task ShouldLeaveOffACommandWithASpentUnit()
    {
        await AddForceAsync(7, campaignMovementRemaining: 1_000, commandId: _COMMAND_ID);
        await AddForceAsync(8, campaignMovementRemaining: 0, commandId: _COMMAND_ID);

        IReadOnlyList<PossibleAction> actions = await new CampaignRemainingMovementCheck(DbFactory).EvaluateAsync(Context(), CancellationToken.None);

        Assert.That(actions, Is.Empty);
    }

    [Test, Description("A Force needing orders carries its healthy, injured and initial strength, which the notifications panel draws its health bar from.")]
    public async Task ShouldCarryTheForcesHealth()
    {
        await AddForceAsync(7, campaignMovementRemaining: 1_000, healthyCount: 60, injuredCount: 15);

        PossibleAction action = (await new CampaignRemainingMovementCheck(DbFactory).EvaluateAsync(Context(), CancellationToken.None)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(action.HealthyCount, Is.EqualTo(60));
            Assert.That(action.InjuredCount, Is.EqualTo(15));
            Assert.That(action.InitialStrength, Is.EqualTo(100));
        });
    }

    [Test, Description("A Force in battle is measured against its battlefield allowance, since campaign movement means nothing on a Battle Map.")]
    public async Task ShouldDescribeBattleForceAgainstBattlefieldMovement()
    {
        await AddForceAsync(8, campaignMovementRemaining: 500);
        await AddBattleAsync(TurnQueueParticipantStatus.TakingTurn, unitId: 8, battleMovementRemaining: 2_000);

        PossibleAction action = (await GetForOnlyBattleAsync()).Single();

        Assert.Multiple(() =>
        {
            Assert.That(action.Description, Is.EqualTo("Settler (2/3)"));
            Assert.That((action.RecordTypeId, action.Id), Is.EqualTo(((int)RecordType.Command, TestUnits.OwnCommandIdOf(8))));
            Assert.That(action.UnitTemplateId, Is.EqualTo(_TEMPLATE_ID));
        });
    }

    [Test, Description("On ending a campaign Turn each Battle is one action however many Units can move in it, with the tile the client opens its map from.")]
    public async Task ShouldListEachBattleOnce()
    {
        await AddForceAsync(7);
        await AddForceAsync(8);
        await AddForceAsync(9);
        await AddBattleAsync(TurnQueueParticipantStatus.TakingTurn, BuildBattleUnit(7, 3_000), BuildBattleUnit(8, 3_000));
        await AddBattleAsync(TurnQueueParticipantStatus.TakingTurn, unitId: 9, battleMovementRemaining: 3_000);

        IReadOnlyList<PossibleAction> actions = await new BattleRemainingMovementCheck(DbFactory).EvaluateAsync(Context(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(actions.Select(action => action.Description), Is.EqualTo(new[] { "Battle at (3, 4): 2 units can still move", "Battle at (3, 4): 1 unit can still move" }));
            Assert.That(actions.Select(action => action.Type), Is.All.EqualTo(PossibleActionType.BattleNeedsOrders));
            Assert.That(actions.Select(action => action.Id), Is.Unique);
            Assert.That(actions.Select(action => (action.XCoord, action.YCoord)), Is.All.EqualTo(((int?)3, (int?)4)));
        });
    }

    [Test, Description("A Force in a Battle where it is not its owner's battle Turn is left off the list, because they could not move it anyway.")]
    public async Task ShouldLeaveOffABattleForceWhenItIsNotItsOwnersBattleTurn()
    {
        await AddForceAsync(8);
        await AddBattleAsync(TurnQueueParticipantStatus.Pending, unitId: 8, battleMovementRemaining: 2_000);

        IReadOnlyList<PossibleAction> actions = await new BattleRemainingMovementCheck(DbFactory).EvaluateAsync(Context(), CancellationToken.None);

        Assert.That(actions, Is.Empty);
    }

    [TestCase(500, 500, true, Description = "A full allowance below 1 still buys one step.")]
    [TestCase(3_000, 1_000, true, Description = "One point buys a step onto open ground.")]
    [TestCase(3_000, 500, false, Description = "Less than 1 left of a bigger allowance buys nothing.")]
    [TestCase(500, 200, false, Description = "An allowance below 1 that is partly spent buys nothing.")]
    [TestCase(0, 0, false, Description = "An allowance of 0 never moves, although none of it has been spent.")]
    public async Task ShouldListABattleForceOnlyWhileItCanStep(long allowance, long remaining, bool isListed)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.CompiledUnitTemplates.Attach(new CompiledUnitTemplate { UnitTemplateId = _TEMPLATE_ID, DisplayName = "Settler", MapImagePath = "settler.png", BodyComponentId = 1 }).Entity.BattlefieldMovementPoints = allowance;
            await context.SaveChangesAsync();
        }

        await AddForceAsync(8);
        await AddBattleAsync(TurnQueueParticipantStatus.TakingTurn, unitId: 8, battleMovementRemaining: remaining);

        IReadOnlyList<PossibleAction> actions = await new BattleRemainingMovementCheck(DbFactory).EvaluateAsync(Context(), CancellationToken.None);

        Assert.That(actions, Has.Count.EqualTo(isListed ? 1 : 0));
    }

    [Test, Description("A Force that has already moved is listed only while it can pay for open ground in its own mode, so the prompt never names one that is stuck.")]
    public async Task ShouldJudgeABattleForceByItsMovementMode([Values] MovementMode mode, [Values(500, 750, 1_000, 1_500, 2_000)] long remaining)
    {
        BattleUnit battleUnit = BuildBattleUnit(8, remaining);
        battleUnit.MovementMode = mode;
        await AddForceAsync(8);
        await AddBattleAsync(TurnQueueParticipantStatus.TakingTurn, battleUnit);

        long openGroundCost = mode switch
        {
            MovementMode.ForcedMarch => 750,
            MovementMode.Stealth => 2_000,
            _ => 1_000
        };

        Assert.That(await GetForOnlyBattleAsync(), Has.Count.EqualTo(remaining >= openGroundCost ? 1 : 0));
    }

    [Test, Description("A group with a spent Unit is left off, because it can step only while all of its Units can, but the Command's other groups are not held back.")]
    public async Task ShouldLeaveOffABattleGroupWithASpentUnit()
    {
        await AddForceAsync(7, commandId: _COMMAND_ID);
        await AddForceAsync(8, commandId: _COMMAND_ID);
        await AddForceAsync(9, commandId: _COMMAND_ID);
        await AddBattleAsync(TurnQueueParticipantStatus.TakingTurn, BuildBattleUnit(7, 3_000), BuildBattleUnit(8, 0), BuildBattleUnit(9, 2_000, groupNumber: 1));

        IReadOnlyList<PossibleAction> actions = await GetForOnlyBattleAsync();

        Assert.That(actions.Select(action => action.Description), Is.EqualTo(new[] { "Settler (2/3)" }));
    }

    /// <summary>What ending the battle Turn reports, in a test with one Battle.</summary>
    private async Task<IReadOnlyList<PossibleAction>> GetForOnlyBattleAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        int battleId = context.Battles.Single().Id;

        return await BattleForceMovementQuery.GetForBattleAsync(context, _GAME_ID, _PLAYER_ID, battleId, CancellationToken.None);
    }

    private static BattleUnit BuildBattleUnit(int unitId, long battleMovementRemaining, int? groupNumber = null)
    {
        return new BattleUnit { UnitInstanceId = unitId, BattleGroupNumber = groupNumber, BattleMapTileId = 900, Size = 100, HealthyCount = 100, BattleMovementRemaining = battleMovementRemaining };
    }

    private Task AddBattleAsync(TurnQueueParticipantStatus status, int unitId, long battleMovementRemaining)
    {
        return AddBattleAsync(status, BuildBattleUnit(unitId, battleMovementRemaining));
    }

    /// <summary>Adds a Battle with the Units deployed in it.</summary>
    private async Task AddBattleAsync(TurnQueueParticipantStatus status, params BattleUnit[] battleUnits)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Battle battle = new() { GameId = _GAME_ID, CampaignMapTileId = _TILE_ID, RowVersion = [] };

        foreach (BattleUnit battleUnit in battleUnits)
        {
            battleUnit.Battle = battle;
        }

        context.BattleUnits.AddRange(battleUnits);

        context.TurnQueues.Add(new TurnQueue
        {
            GameId = _GAME_ID,
            QueueType = TurnQueueType.Battle,
            RowVersion = [],
            Battle = battle,
            TurnQueueParticipants = [new TurnQueueParticipant { PlayerId = _PLAYER_ID, TurnOrder = 1, Status = status, IsActiveInLane = true, RowVersion = [] }]
        });

        await context.SaveChangesAsync();
    }
}
