using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.ForceOrders.SetMovementMode;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="SetMovementModeHandler"/>: which Forces an order changes, and what refuses it. Also for
/// <see cref="GetMovementModeOptionsHandler"/>, which has to agree with it.
/// </summary>
/// <remarks>
/// On the in-memory tier: one save and no transaction. Every order names the lone Unit of one Command and the first of two Units in another.
/// </remarks>
[TestFixture]
internal class SetMovementModeHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;
    private const int _TILE_ID = 100;
    private const int _PLAIN_TEMPLATE_ID = 10;
    private const int _CONSPICUOUS_TEMPLATE_ID = 11;
    private const int _LONE_COMMAND_ID = 20;
    private const int _PAIRED_COMMAND_ID = 21;
    private const int _LONE_UNIT_ID = 30;
    private const int _NAMED_UNIT_ID = 31;
    private const int _UNNAMED_UNIT_ID = 32;

    private IOwnCampaignTurnService _ownCampaignTurnService = null!;

    /// <summary>What can stop a Force changing mode, put on a Unit the order does not name.</summary>
    public enum Obstacle
    {
        InBattle,
        Building,
        Conspicuous
    }

    [SetUp]
    public async Task SetUpAsync()
    {
        _ownCampaignTurnService = Substitute.For<IOwnCampaignTurnService>();
        TheTurnServiceAnswers(ServiceResult<OwnCampaignTurn>.Succeed(new OwnCampaignTurn(PlayerTurnId: 1, RoundNumber: 1)));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CompiledUnitTemplates.AddRange(BuildTemplate(_PLAIN_TEMPLATE_ID), BuildTemplate(_CONSPICUOUS_TEMPLATE_ID, CapabilityTagCodes.CONSPICUOUS));
        context.Commands.AddRange(BuildCommand(_LONE_COMMAND_ID), BuildCommand(_PAIRED_COMMAND_ID));
        context.UnitInstances.AddRange(BuildUnit(_LONE_UNIT_ID, _LONE_COMMAND_ID), BuildUnit(_NAMED_UNIT_ID, _PAIRED_COMMAND_ID), BuildUnit(_UNNAMED_UNIT_ID, _PAIRED_COMMAND_ID));

        await context.SaveChangesAsync();
    }

    [Test, Description("A Command has one mode, so naming any Unit of it is enough, and each Force selected with it changes too, from any mode to any other.")]
    public async Task ShouldChangeEverySelectedForceAsync([Values] MovementMode from, [Values] MovementMode to)
    {
        await StartInAsync(from);

        ServiceResultBase result = await HandleAsync(to);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(await ReadModesAsync(), Is.All.EqualTo(to));
        }
    }

    [Test, Description("Changing mode keeps the one left behind on record when any Unit of the Force, named or not, has acted in it.")]
    public async Task ShouldRecordTheModeLeftBehindWhenActedInAsync([Values] bool hasActed)
    {
        await StartInAsync(MovementMode.ForcedMarch);
        await ChangeUnnamedUnitAsync(unit => unit.CampaignMovementRemaining = unit.CampaignMovementAtModeEntry - (hasActed ? 500 : 0));

        await HandleAsync(MovementMode.Stealth);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        Command command = await context.Commands.SingleAsync(command => command.Id == _PAIRED_COMMAND_ID);

        Assert.That(command.ActedMovementModes, Is.EqualTo(hasActed ? MovementModes.ForcedMarch : MovementModes.None));
    }

    [Test, Description("An obstacle on any Unit of any selected Force leaves them all as they were, and being conspicuous is an obstacle to Stealth alone.")]
    public async Task ShouldChangeNoForceWhenOneCannotAsync([Values] Obstacle obstacle, [Values] MovementMode to)
    {
        MovementMode from = AnyModeExcept(to);
        await StartInAsync(from);
        await PutInTheWayAsync(obstacle);

        bool shouldSucceed = obstacle == Obstacle.Conspicuous && to != MovementMode.Stealth;
        ServiceResultBase result = await HandleAsync(to);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.EqualTo(shouldSucceed));
            Assert.That(await ReadModesAsync(), Is.All.EqualTo(shouldSucceed ? to : from));
        }
    }

    [Test, Description("A Unit with no troops left gives nobody away, as in the spotting roll.")]
    public async Task ShouldIgnoreAConspicuousUnitWithNoTroopsAsync()
    {
        await PutInTheWayAsync(Obstacle.Conspicuous);
        await ChangeUnnamedUnitAsync(unit => unit.HealthyCount = 0);

        ServiceResultBase result = await HandleAsync(MovementMode.Stealth);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }

    [TestCase(_OTHER_PLAYER_ID, _GAME_ID, ServiceResultStatus.Forbidden, Description = "Another Player's Force cannot be changed, even alongside one's own.")]
    [TestCase(_PLAYER_ID, _GAME_ID + 1, ServiceResultStatus.NotFound, Description = "A Force in another game is not found, even alongside one in this game.")]
    public async Task ShouldRefuseASelectionThatIsNotAllTheCallersAsync(int ownerId, int gameId, ServiceResultStatus expected)
    {
        const int STRANGER_ID = 33;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.UnitInstances.Add(TestUnits.WithCommand(new UnitInstance { Id = STRANGER_ID, GameId = gameId, PlayerId = ownerId, CampaignMapTileId = _TILE_ID, UnitTemplateId = _PLAIN_TEMPLATE_ID, HealthyCount = 10 }));
            await context.SaveChangesAsync();
        }

        ServiceResultBase result = await HandleAsync(MovementMode.Stealth, _LONE_UNIT_ID, STRANGER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(expected));
            Assert.That(await ReadModesAsync(), Is.All.EqualTo(MovementMode.Normal));
        }
    }

    [Test, Description("Changing mode is an order like any other, so it waits for the Player's own Turn.")]
    public async Task ShouldRefuseOutsideThePlayersOwnTurnAsync()
    {
        TheTurnServiceAnswers(ServiceResult<OwnCampaignTurn>.Forbidden("Not your turn."));

        ServiceResultBase result = await HandleAsync(MovementMode.Stealth);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
            Assert.That(await ReadModesAsync(), Is.All.EqualTo(MovementMode.Normal));
        }
    }

    [Test, Description("The picker gives the reason the order would, even when the conspicuous Unit is one the selection does not name.")]
    public async Task ShouldReportTheRefusalTheOrderWouldGiveAsync([Values] bool isConspicuous)
    {
        if (isConspicuous)
        {
            await PutInTheWayAsync(Obstacle.Conspicuous);
        }

        ServiceResult<MovementModeOptions> options = await GetOptionsAsync(_PLAYER_ID);
        ServiceResultBase order = await HandleAsync(MovementMode.Stealth);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(options.HasSucceeded, Is.True);
            Assert.That(options.SuccessValue?.StealthRefusal, isConspicuous ? Is.Not.Null : Is.Null);
            Assert.That(options.SuccessValue?.StealthRefusal, Is.EqualTo(order.Errors?.SingleOrDefault()));
        }
    }

    [Test, Description("Acting in any mode but Stealth delays it, whether that mode is still the current one or has since been left.")]
    public async Task ShouldReportStealthAsDelayedOnceActedInAnotherModeAsync([Values] MovementMode actedIn, [Values] bool hasActed, [Values] bool hasLeftIt)
    {
        await StartInAsync(actedIn);

        if (hasActed)
        {
            await ChangeUnnamedUnitAsync(unit => unit.CampaignMovementRemaining = unit.CampaignMovementAtModeEntry - 500);
        }

        if (hasLeftIt)
        {
            await HandleAsync(MovementMode.Stealth);
        }

        ServiceResult<MovementModeOptions> options = await GetOptionsAsync(_PLAYER_ID);

        Assert.That(options.SuccessValue?.IsStealthDelayed, Is.EqualTo(hasActed && actedIn != MovementMode.Stealth));
    }

    [Test, Description("Another Player's Force reads as not found, so nothing about how it has travelled is given away.")]
    public async Task ShouldNotReportOnAnotherPlayersForceAsync()
    {
        ServiceResult<MovementModeOptions> options = await GetOptionsAsync(_OTHER_PLAYER_ID);

        Assert.That(options.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    private static MovementMode AnyModeExcept(MovementMode mode)
    {
        return Enum.GetValues<MovementMode>().First(candidate => candidate != mode);
    }

    private static CompiledUnitTemplate BuildTemplate(int id, params string[] tagCodes)
    {
        return new CompiledUnitTemplate
        {
            UnitTemplateId = id,
            DisplayName = $"Template {id}",
            MapImagePath = "unit.png",
            BodyComponentId = 1,
            Capabilities = [.. tagCodes.Select(code => new CompiledUnitTemplateCapability { TagCode = code, DisplayName = code })]
        };
    }

    private static Command BuildCommand(int id)
    {
        return new Command { Id = id, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _TILE_ID };
    }

    private static UnitInstance BuildUnit(int id, int commandId)
    {
        return TestUnits.WithCommand(
            new UnitInstance { Id = id, GameId = _GAME_ID, PlayerId = _PLAYER_ID, CampaignMapTileId = _TILE_ID, UnitTemplateId = _PLAIN_TEMPLATE_ID, HealthyCount = 10 },
            commandId);
    }

    private void TheTurnServiceAnswers(ServiceResult<OwnCampaignTurn> answer)
    {
        _ownCampaignTurnService.GetOwnCampaignTurnAsync(_GAME_ID, _PLAYER_ID, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(answer);
    }

    private Task<ServiceResultBase> HandleAsync(MovementMode mode, params int[] unitIds)
    {
        var handler = new SetMovementModeHandler(NullLogger<SetMovementModeHandler>.Instance, DbFactory, _ownCampaignTurnService);

        return handler.Handle(new SetMovementModeRequest(_GAME_ID, _PLAYER_ID, unitIds.Length == 0 ? [_LONE_UNIT_ID, _NAMED_UNIT_ID] : unitIds, mode), CancellationToken.None);
    }

    private Task<ServiceResult<MovementModeOptions>> GetOptionsAsync(int playerId)
    {
        var handler = new GetMovementModeOptionsHandler(NullLogger<GetMovementModeOptionsHandler>.Instance, DbFactory);

        return handler.Handle(new GetMovementModeOptionsRequest(_GAME_ID, playerId, [_LONE_UNIT_ID, _NAMED_UNIT_ID]), CancellationToken.None);
    }

    private async Task StartInAsync(MovementMode mode)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        foreach (Command command in await context.Commands.ToListAsync())
        {
            command.MovementMode = mode;
        }

        await context.SaveChangesAsync();
    }

    private Task PutInTheWayAsync(Obstacle obstacle)
    {
        return ChangeUnnamedUnitAsync(unit =>
        {
            switch (obstacle)
            {
                case Obstacle.InBattle:
                    unit.BattleId = 1;
                    break;
                case Obstacle.Building:
                    unit.BuildingStructureInstanceId = 1;
                    break;
                default:
                    unit.UnitTemplateId = _CONSPICUOUS_TEMPLATE_ID;
                    break;
            }
        });
    }

    private async Task ChangeUnnamedUnitAsync(Action<UnitInstance> change)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        change(await context.UnitInstances.SingleAsync(unit => unit.Id == _UNNAMED_UNIT_ID));
        await context.SaveChangesAsync();
    }

    private async Task<List<MovementMode>> ReadModesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.Commands.Select(command => command.MovementMode).ToListAsync();
    }
}
