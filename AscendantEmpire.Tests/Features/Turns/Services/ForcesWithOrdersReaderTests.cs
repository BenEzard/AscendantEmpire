using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Tests.Features.Turns.Services;

/// <summary>
/// Tests which Forces <see cref="ForcesWithOrdersReader"/> lists as needing no orders, and the reason it gives for each.
/// </summary>
/// <remarks>
/// In-memory: a single LINQ read that projects only scalars.
/// </remarks>
[TestFixture]
internal class ForcesWithOrdersReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _TILE_ID = 40;
    private const int _TEMPLATE_ID = 5;
    private const int _COMMAND_ID = 40;

    [SetUp]
    public async Task SetUpFixture()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _TILE_ID });
        context.UnitTemplates.Add(new UnitTemplate { Id = _TEMPLATE_ID, DisplayName = "Settler", MapImagePath = "settler.png", BodyComponentId = 1 });
        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = _TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1,
            OrganisationTag = new Tag { Code = "settler", DisplayName = "Settler", TagType = TagType.MilitaryOrganisationalGroup, LeadershipModel = LeadershipModel.Unled }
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

    private async Task AddForceAsync(int id, long movementRemaining, long movementAtTurnStart, int? buildingStructureInstanceId = null, int? commandId = null, int? battleId = null, int healthyCount = 100)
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
            CampaignMovementRemaining = movementRemaining,
            CampaignMovementAtTurnStart = movementAtTurnStart,
            BuildingStructureInstanceId = buildingStructureInstanceId,
            BattleId = battleId
        };

        context.UnitInstances.Add(TestUnits.WithCommand(unit, commandId));
        await context.SaveChangesAsync();
    }

    private Task<IReadOnlyList<PossibleAction>> ReadAsync()
    {
        return new ForcesWithOrdersReader(DbFactory).GetForcesWithOrdersAsync(_GAME_ID, _PLAYER_ID, CancellationToken.None);
    }

    [TestCase(1_000, 1_000, 40, "Building Settlement", Description = "A builder has its orders, even with movement left.")]
    [TestCase(-500, -500, 40, "Building Settlement", Description = "A builder that is also out of movement shows its order, which says more.")]
    [TestCase(0, 0, null, "No movement points", Description = "A Force that opened its Turn on zero has nothing to act with.")]
    [TestCase(-500, -500, null, "No movement points", Description = "A Force still in movement debt is recovering.")]
    public async Task ShouldListTheForceWithItsReason(long movementRemaining, long movementAtTurnStart, int? buildingStructureInstanceId, string expectedDetail)
    {
        await AddForceAsync(7, movementRemaining, movementAtTurnStart, buildingStructureInstanceId);

        PossibleAction force = (await ReadAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(force.Type, Is.EqualTo(PossibleActionType.ForceHasOrders));
            Assert.That(force.Description, Is.EqualTo("Settler"));
            Assert.That(force.Detail, Is.EqualTo(expectedDetail));
            Assert.That(force.Id, Is.EqualTo(TestUnits.OwnCommandIdOf(7)));
            Assert.That(force.RecordTypeId, Is.EqualTo((int)RecordType.Command));
            Assert.That((force.XCoord, force.YCoord), Is.EqualTo(((int?)3, (int?)4)));
        }
    }

    [Test, Description("A Force that can move, has just spent its movement, is in battle or has no troops is left off, because none of those is busy or recovering.")]
    public async Task ShouldLeaveOffForcesThatAreNeitherBusyNorRecovering()
    {
        await AddForceAsync(7, movementRemaining: 1_000, movementAtTurnStart: 1_000);
        await AddForceAsync(8, movementRemaining: -500, movementAtTurnStart: 1_000);
        await AddForceAsync(9, movementRemaining: 0, movementAtTurnStart: 0, battleId: 60);
        await AddForceAsync(10, movementRemaining: 0, movementAtTurnStart: 0, healthyCount: 0);

        Assert.That(await ReadAsync(), Is.Empty);
    }

    [Test, Description("A Command held back by one recovering Unit is listed once, under its own id and with its total strength.")]
    public async Task ShouldListACommandAsOneForce()
    {
        await AddForceAsync(7, movementRemaining: 1_000, movementAtTurnStart: 1_000, commandId: _COMMAND_ID);
        await AddForceAsync(8, movementRemaining: -500, movementAtTurnStart: -500, commandId: _COMMAND_ID);

        PossibleAction force = (await ReadAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(force.Id, Is.EqualTo(_COMMAND_ID));
            Assert.That(force.RecordTypeId, Is.EqualTo((int)RecordType.Command));
            Assert.That(force.Detail, Is.EqualTo("No movement points"));
            Assert.That(force.HealthyCount, Is.EqualTo(200));
        }
    }

    [Test, Description("A Command is named after the Units it has, so one holding only settlers still reads as Settler.")]
    public async Task ShouldNameACommandAfterItsUnits([Values(1, 2, 3)] int unitCount)
    {
        for (int id = 1; id <= unitCount; id++)
        {
            await AddForceAsync(id, movementRemaining: 0, movementAtTurnStart: 0, commandId: _COMMAND_ID);
        }

        Assert.That((await ReadAsync()).Single().Description, Is.EqualTo(unitCount == 1 ? "Settler" : "Command"));
    }
}
