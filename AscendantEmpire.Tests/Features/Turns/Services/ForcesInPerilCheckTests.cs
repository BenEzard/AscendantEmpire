using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions.Checks;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Turns;

using NSubstitute;

namespace AscendantEmpire.Tests.Features.Turns.Services;

/// <summary>
/// Tests how the forces-in-peril check words and flags the Forces its reader finds, which is what the notifications panel shows for them.
/// </summary>
/// <remarks>
/// In-memory: the check is a single LINQ read projecting scalars off <see cref="CompiledUnitTemplate"/>, and the peril judgement itself is substituted.
/// </remarks>
[TestFixture]
internal class ForcesInPerilCheckTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _TILE_ID = 40;
    private const int _TEMPLATE_ID = 5;
    private const int _COMMAND_ID = 30;

    [SetUp]
    public async Task SetUpFixture()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitTemplates.Add(new UnitTemplate
        {
            Id = _TEMPLATE_ID,
            DisplayName = "Scout",
            MapImagePath = "scout.png",
            BodyComponentId = 1
        });

        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = _TEMPLATE_ID,
            DisplayName = "Scout",
            MapImagePath = "scout.png",
            BodyComponentId = 1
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

        context.UnitInstances.Add(TestUnits.WithCommand(BuildUnit(7)));
        context.UnitInstances.Add(TestUnits.WithCommand(BuildUnit(8, buildingStructureInstanceId: 900)));

        await context.SaveChangesAsync();
    }

    private static UnitInstance BuildUnit(int id, int? buildingStructureInstanceId = null)
    {
        return new UnitInstance
        {
            Id = id,
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            CampaignMapTileId = _TILE_ID,
            UnitTemplateId = _TEMPLATE_ID,
            Name = "Alpha",
            InitialStrength = 1,
            HealthyCount = 0,
            InjuredCount = 1,
            BuildingStructureInstanceId = buildingStructureInstanceId
        };
    }

    private ForcesInPerilCheck Check(params int[] perilForceIds)
    {
        IForcePerilReader perilReader = Substitute.For<IForcePerilReader>();
        perilReader.GetForcesInPerilAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, _PLAYER_ID, Arg.Any<CancellationToken>()).Returns((IReadOnlySet<int>)perilForceIds.ToHashSet());

        return new ForcesInPerilCheck(DbFactory, perilReader);
    }

    private static PossibleActionContext Context()
    {
        return new PossibleActionContext(_GAME_ID, _PLAYER_ID, currentRoundNumber: 1);
    }

    [Test, Description("A Force in peril is raised as a high-priority peril action that warns of starvation, jumps to its tile and carries its health.")]
    public async Task ShouldRaiseAForceInPerilAsHighPriority()
    {
        PossibleAction action = (await Check(7).EvaluateAsync(Context(), CancellationToken.None)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(action.Type, Is.EqualTo(PossibleActionType.ForceInPeril));
            Assert.That(action.IsHighPriority, Is.True);
            Assert.That(action.Description, Is.EqualTo("Starvation imminent."));
            Assert.That(action.Id, Is.EqualTo(TestUnits.OwnCommandIdOf(7)));
            Assert.That(action.RecordTypeId, Is.EqualTo((int)RecordType.Command));
            Assert.That(action.UnitTemplateId, Is.EqualTo(_TEMPLATE_ID));
            Assert.That(action.XCoord, Is.EqualTo(3));
            Assert.That(action.YCoord, Is.EqualTo(4));
            Assert.That(action.HealthyCount, Is.EqualTo(0));
            Assert.That(action.InjuredCount, Is.EqualTo(1));
            Assert.That(action.InitialStrength, Is.EqualTo(1));
        });
    }

    [Test, Description("A builder in peril is still raised, unlike on the needs-orders list, because the warning is about the Force and not its orders.")]
    public async Task ShouldRaiseABuilderInPeril()
    {
        IReadOnlyList<PossibleAction> actions = await Check(7, 8).EvaluateAsync(Context(), CancellationToken.None);

        Assert.That(actions.Select(action => action.Id), Is.EqualTo(new[] { TestUnits.OwnCommandIdOf(7), TestUnits.OwnCommandIdOf(8) }));
    }

    [Test, Description("A Command is warned about once however many of its Units are in peril, and with only their strength, because the rest of it will survive.")]
    public async Task ShouldRaiseACommandOnceWithTheStrengthOfItsUnitsInPeril([Values(1, 2, 3)] int perilCount)
    {
        int[] unitIds = [11, 12, 13];

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _TILE_ID });
            await context.SaveChangesAsync();

            context.UnitInstances.AddRange(unitIds.Select(id => TestUnits.WithCommand(BuildUnit(id), _COMMAND_ID)));
            await context.SaveChangesAsync();
        }

        PossibleAction action = (await Check(unitIds[..perilCount]).EvaluateAsync(Context(), CancellationToken.None)).Single();

        Assert.That((action.Id, action.HealthyCount, action.InjuredCount, action.InitialStrength), Is.EqualTo((_COMMAND_ID, (int?)0, (int?)perilCount, (int?)perilCount)));
    }

    [Test, Description("Nothing is raised when the reader finds no Force in peril.")]
    public async Task ShouldRaiseNothingWhenNoForceIsInPeril()
    {
        IReadOnlyList<PossibleAction> actions = await Check().EvaluateAsync(Context(), CancellationToken.None);

        Assert.That(actions, Is.Empty);
    }
}
