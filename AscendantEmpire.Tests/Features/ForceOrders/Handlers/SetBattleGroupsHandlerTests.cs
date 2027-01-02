using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Classes;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="SetBattleGroupsHandler"/>: the pieces and groups a Force is left in for its Battle, and what is refused.
/// </summary>
/// <remarks>
/// In-memory, with an organisation whose formations are 10, 50 and 100. Every Unit starts at a size of 50. Groups are written as <c>1:30|1:20,2:50</c>, a Unit id and a size for each piece.
/// </remarks>
[TestFixture]
internal class SetBattleGroupsHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _OTHER_PLAYER_ID = 2;
    private const int _COMMAND_ID = 5;
    private const int _OTHER_COMMAND_ID = 6;
    private const int _BATTLE_ID = 10;
    private const int _BATTLE_TILE_ID = 100;
    private const int _COMMISSIONED_ID = 1;
    private const int _UNLED_ID = 2;
    private const long _MOVEMENT = 1_000;

    private IMediator _mediator = null!;

    [SetUp]
    public async Task SetUpTemplatesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AddTemplate(context, _COMMISSIONED_ID, LeadershipModel.Commissioned);
        AddTemplate(context, _UNLED_ID, LeadershipModel.Unled);
        context.Commands.AddRange(new[] { _COMMAND_ID, _OTHER_COMMAND_ID }.Select(id => new Command { Id = id, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID }));

        await context.SaveChangesAsync();

        _mediator = Substitute.For<IMediator>();
        _mediator
            .Send(new GetOrganisationStructureRequest(_PLAYER_ID, _COMMISSIONED_ID), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<OrganisationStructureView>.Succeed(new OrganisationStructureView
            {
                TagId = _COMMISSIONED_ID,
                TagCode = "Infantry",
                TagDisplayName = "Infantry",
                MaxTiers = 3,
                RankTitles = [],
                RankMaxSoldiers = [],
                IsDefault = true,
                Tiers =
                [
                    new OrganisationTierView { TierIndex = 1, Name = "Company", NamePlural = null, Multiplier = 10 },
                    new OrganisationTierView { TierIndex = 2, Name = "Platoon", NamePlural = null, Multiplier = 5 },
                    new OrganisationTierView { TierIndex = 3, Name = "Battalion", NamePlural = null, Multiplier = 2 }
                ]
            }));
    }

    [Test, Description("Each group gets a number of its own, the first stays with the Command, and the Command and movement are untouched.")]
    public async Task ShouldDivideTheCommandForFreeAsync()
    {
        await AddUnitsAsync(BuildUnit(1), BuildUnit(2), BuildUnit(3), BuildUnit(4));

        ServiceResultBase result = await SetGroupsAsync("1:50,3:50|2:50|4:50");

        BattleUnit[] pieces = await ReadPiecesAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
            Assert.That(pieces.Select(piece => (piece.UnitInstanceId, piece.BattleGroupNumber)), Is.EqualTo(new (int, int?)[] { (1, null), (2, 1), (3, null), (4, 2) }));
            Assert.That(pieces, Has.All.Matches<BattleUnit>(piece => piece.UnitInstance.CommandId == _COMMAND_ID && piece.BattleMovementRemaining == _MOVEMENT));
        }
    }

    [Test, Description("A lone Unit can be divided, and the Unit itself is not touched.")]
    public async Task ShouldDivideALoneUnitAsync()
    {
        await AddUnitsAsync(BuildUnit(1, commandId: null, healthy: 32, injured: 8));

        await SetGroupsAsync("1:30|1:20");

        BattleUnit[] pieces = await ReadPiecesAsync();
        UnitInstance unit = pieces[0].UnitInstance;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pieces.Select(piece => (piece.BattleGroupNumber, piece.Size, piece.HealthyCount + piece.InjuredCount)), Is.EqualTo(new (int?, int, int)[] { (null, 30, 24), (1, 20, 16) }));
            Assert.That(pieces.Sum(piece => piece.InjuredCount), Is.EqualTo(8));
            Assert.That((unit.InitialStrength, unit.HealthyCount, unit.InjuredCount), Is.EqualTo((50, 32, 8)));
        }
    }

    [TestCase("1:40|1:10,2:50", "1::40 1:1:10 2:1:50", Description = "A formation can stand with another Unit of its Command.")]
    [TestCase("1:30,2:50|1:10,1:10", "1::30 1:1:20 2::50", Description = "Pieces of one Unit in the same group fight as one, even when neither is what was left behind.")]
    public async Task ShouldPlacePiecesAsync(string groups, string expectedPieces)
    {
        await AddUnitsAsync(BuildUnit(1), BuildUnit(2));

        await SetGroupsAsync(groups);

        Assert.That(Describe(await ReadPiecesAsync()), Is.EqualTo(expectedPieces));
    }

    [Test, Description("One group of everything puts a divided Unit back together with all its troops.")]
    public async Task ShouldPutAUnitBackTogetherAsync()
    {
        await AddUnitsAsync(BuildUnit(1, healthy: 32, injured: 8), BuildUnit(2));
        await SetGroupsAsync("1:20|1:20,2:50|1:10");

        await SetGroupsAsync("1:50,2:50");

        BattleUnit[] pieces = await ReadPiecesAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Describe(pieces), Is.EqualTo("1::50 2::50"));
            Assert.That((pieces[0].HealthyCount, pieces[0].InjuredCount), Is.EqualTo((32, 8)));
        }
    }

    [Test, Description("Dividing and rejoining replaces the rows, so each new one has to be given the mode the Force waits in.")]
    public async Task ShouldKeepTheMovementModeAsync([Values] MovementMode mode, [Values("1:50", "1:20|1:30")] string regrouped)
    {
        await AddUnitsAsync(BuildUnit(1));

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            (await context.BattleUnits.SingleAsync()).MovementMode = mode;
            await context.SaveChangesAsync();
        }

        await SetGroupsAsync("1:10|1:40");
        await SetGroupsAsync(regrouped);

        BattleUnit[] pieces = await ReadPiecesAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pieces, Has.Length.EqualTo(regrouped.Split('|').Length));
            Assert.That(pieces.Select(piece => piece.MovementMode), Is.All.EqualTo(mode));
        }
    }

    [Test, Description("A deployed piece is fixed, and only what still waits is shared out again.")]
    public async Task ShouldRegroupOnlyWhatStillWaitsAsync()
    {
        await AddUnitsAsync(BuildUnit(1, commandId: null));
        await SetGroupsAsync("1:20|1:20|1:10");
        await DeployAsync(groupNumber: null);

        ServiceResultBase result = await SetGroupsAsync("1:10|1:20");

        BattleUnit[] pieces = await ReadPiecesAsync();
        BattleUnit deployed = pieces.Single(piece => piece.BattleMapTileId != null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
            Assert.That((deployed.BattleGroupNumber, deployed.Size, deployed.HealthyCount), Is.EqualTo(((int?)null, 20, 20)));
            Assert.That(pieces.Where(piece => piece != deployed).Select(piece => (piece.BattleGroupNumber, piece.Size)), Is.EqualTo(new (int?, int)[] { (1, 10), (2, 20) }));
        }
    }

    [Test, Description("Once a group is deployed nobody still waiting can end up in it, whichever number it has.")]
    public async Task ShouldKeepTheWaitingUnitsOutOfDeployedGroupsAsync()
    {
        await AddUnitsAsync(BuildUnit(1), BuildUnit(2), BuildUnit(3), BuildUnit(4));
        await SetGroupsAsync("1:50|3:50,4:50|2:50");
        await DeployAsync(groupNumber: null);
        await DeployAsync(groupNumber: 2);

        await SetGroupsAsync("3:50|4:50");

        Assert.That(Describe(await ReadPiecesAsync()), Is.EqualTo("1::50 2:2:50 3:1:50 4:3:50"));
    }

    [Test, Description("A Unit with no troops left has nothing to deploy, so it is not asked for.")]
    public async Task ShouldNotAskForAWipedOutUnitAsync()
    {
        await AddUnitsAsync(BuildUnit(1), BuildUnit(2), BuildUnit(3, healthy: 0));

        ServiceResultBase result = await SetGroupsAsync("1:50|2:50");

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
    }

    [TestCase("1:50,3:50|2:50", false, Description = "Two whole Units of different types.")]
    [TestCase("1:40|1:10,3:50|2:50", false, Description = "A formation counts as the type of the Unit it is cut from.")]
    [TestCase("1:50,2:50|3:50", true, Description = "Units of one type can stand together.")]
    public async Task ShouldKeepEachGroupToOneUnitTypeAsync(string groups, bool isAllowed)
    {
        await AddUnitsAsync(BuildUnit(1), BuildUnit(2), BuildUnit(3, templateId: _UNLED_ID));

        ServiceResultBase result = await SetGroupsAsync(groups);

        Assert.That(result.Errors, Is.EqualTo(isAllowed ? Array.Empty<string>() : [BattleTileRules.ONE_UNIT_TYPE_MESSAGE]));
    }

    [TestCase("1:50", ServiceResultStatus.GenericError, Description = "Leaving out a waiting Unit could put it in a group nobody chose.")]
    [TestCase("1:50,2:50|3:50", ServiceResultStatus.GenericError, Description = "A deployed Unit can no longer be regrouped.")]
    [TestCase("1:50,2:50|", ServiceResultStatus.GenericError, Description = "A group with nobody in it could not be deployed.")]
    [TestCase("1:50,2:50|1:0", ServiceResultStatus.GenericError, Description = "A piece needs a size.")]
    [TestCase("1:50,2:50|4:50", ServiceResultStatus.GenericError, Description = "A group never spans two Commands.")]
    [TestCase("5:30|5:10", ServiceResultStatus.GenericError, Description = "Pieces that fall short would lose soldiers.")]
    [TestCase("5:45|5:5", ServiceResultStatus.GenericError, Description = "Nothing smaller than the smallest formation can be cut.")]
    [TestCase("8:30|8:20", ServiceResultStatus.GenericError, Description = "An unled Unit only moves whole in a battle.")]
    [TestCase("9:10|9:10|9:10|9:10|9:10", ServiceResultStatus.GenericError, Description = "A piece with no troops could not be deployed.")]
    [TestCase("6:50", ServiceResultStatus.GenericError, Description = "Outside a Battle a Command is split on the campaign map instead.")]
    [TestCase("7:50", ServiceResultStatus.Forbidden, Description = "Only the owner divides a Command.")]
    [TestCase("99:50", ServiceResultStatus.NotFound, Description = "A Unit that is not in this game is reported missing.")]
    public async Task ShouldRefuseAsync(string groups, ServiceResultStatus expectedStatus)
    {
        await AddUnitsAsync(
            BuildUnit(1),
            BuildUnit(2),
            BuildUnit(3),
            BuildUnit(4, commandId: _OTHER_COMMAND_ID),
            BuildUnit(5, commandId: null),
            BuildUnit(6, commandId: null, battleId: null),
            BuildUnit(7, commandId: null, playerId: _OTHER_PLAYER_ID),
            BuildUnit(8, commandId: null, templateId: _UNLED_ID),
            BuildUnit(9, commandId: null, healthy: 3));

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            (await context.BattleUnits.SingleAsync(piece => piece.UnitInstanceId == 3)).BattleMapTileId = _BATTLE_TILE_ID;
            await context.SaveChangesAsync();
        }

        string before = Describe(await ReadPiecesAsync());

        ServiceResultBase result = await SetGroupsAsync(groups);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(Describe(await ReadPiecesAsync()), Is.EqualTo(before));
        }
    }

    private Task<ServiceResultBase> SetGroupsAsync(string groups)
    {
        BattleGroup[] battleGroups =
        [
            .. groups.Split('|').Select(group => new BattleGroup
            {
                Pieces =
                [
                    .. group.Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(piece => piece.Split(':'))
                        .Select(piece => new BattleGroupPiece { UnitInstanceId = int.Parse(piece[0]), Size = int.Parse(piece[1]) })
                ]
            })
        ];

        return new SetBattleGroupsHandler(NullLogger<SetBattleGroupsHandler>.Instance, DbFactory, _mediator)
            .Handle(new SetBattleGroupsRequest(_GAME_ID, _PLAYER_ID, battleGroups), CancellationToken.None);
    }

    /// <summary>Adds the Units, each with one whole <see cref="BattleUnit"/> waiting when it is in a Battle.</summary>
    private async Task AddUnitsAsync(params UnitInstance[] units)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.AddRange(units);
        context.BattleUnits.AddRange(units.Where(unit => unit.BattleId != null).Select(unit => new BattleUnit
        {
            BattleId = unit.BattleId!.Value,
            UnitInstanceId = unit.Id,
            Size = unit.InitialStrength,
            HealthyCount = unit.HealthyCount,
            InjuredCount = unit.InjuredCount,
            BattleMovementRemaining = _MOVEMENT
        }));

        await context.SaveChangesAsync();
    }

    private async Task DeployAsync(int? groupNumber)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        foreach (BattleUnit piece in await context.BattleUnits.Where(piece => piece.BattleGroupNumber == groupNumber).ToListAsync())
        {
            piece.BattleMapTileId = _BATTLE_TILE_ID;
        }

        await context.SaveChangesAsync();
    }

    private async Task<BattleUnit[]> ReadPiecesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.BattleUnits.AsNoTracking().Include(piece => piece.UnitInstance).OrderBy(piece => piece.UnitInstanceId).ThenBy(piece => piece.BattleGroupNumber).ToArrayAsync();
    }

    /// <summary>Each piece as its Unit id, group number and size.</summary>
    private static string Describe(BattleUnit[] pieces)
    {
        return string.Join(' ', pieces.Select(piece => $"{piece.UnitInstanceId}:{piece.BattleGroupNumber}:{piece.Size}"));
    }

    private static void AddTemplate(AscendantEmpireContext context, int id, LeadershipModel leadershipModel)
    {
        context.Tags.Add(new Tag { Id = id, Code = $"Tag{id}", DisplayName = $"Tag {id}", TagType = TagType.MilitaryOrganisationalGroup, LeadershipModel = leadershipModel });
        context.UnitTemplates.Add(new UnitTemplate { Id = id, DisplayName = $"Template {id}", MapImagePath = "unit.png", BodyComponentId = 1 });
        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate { UnitTemplateId = id, DisplayName = $"Template {id}", MapImagePath = "unit.png", BodyComponentId = 1, OrganisationTagId = id });
    }

    private static UnitInstance BuildUnit(
        int id,
        int? commandId = _COMMAND_ID,
        int? battleId = _BATTLE_ID,
        int playerId = _PLAYER_ID,
        int healthy = 50,
        int injured = 0,
        int templateId = _COMMISSIONED_ID)
    {
        UnitInstance unit = new()
        {
            Id = id,
            GameId = _GAME_ID,
            PlayerId = playerId,
            BattleId = battleId,
            UnitTemplateId = templateId,
            InitialStrength = 50,
            HealthyCount = healthy,
            InjuredCount = injured
        };

        return TestUnits.WithCommand(unit, commandId);
    }
}
