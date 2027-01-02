using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="SetBattleMovementModeHandler"/>: which pieces change together, and what is refused.
/// </summary>
/// <remarks>
/// In-memory. A <see cref="BattleUnit"/> has its Unit's id plus 500, so that the two cannot be confused. Pieces 501 and 502 are one group, 503 is another group of the same Command, and 504
/// waits to be deployed.
/// </remarks>
[TestFixture]
internal class SetBattleMovementModeHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _OTHER_PLAYER_ID = 2;
    private const int _COMMAND_ID = 5;
    private const int _BATTLE_ID = 10;
    private const int _PLAIN_TEMPLATE_ID = 1;
    private const int _CONSPICUOUS_TEMPLATE_ID = 2;
    private const long _MOVEMENT = 6_000;

    /// <summary>Where a conspicuous Unit is, seen from the group being changed.</summary>
    public enum ConspicuousUnit
    {
        InTheGroup,
        InTheGroupWithNoTroops,
        InAnotherGroup
    }

    [SetUp]
    public async Task SetUpBattleAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CompiledUnitTemplates.AddRange(BuildTemplate(_PLAIN_TEMPLATE_ID), BuildTemplate(_CONSPICUOUS_TEMPLATE_ID, CapabilityTagCodes.CONSPICUOUS));
        context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID });
        context.Battles.Add(new Battle { Id = _BATTLE_ID, GameId = _GAME_ID });
        context.TurnQueues.Add(new TurnQueue
        {
            Id = 1,
            GameId = _GAME_ID,
            QueueType = TurnQueueType.Battle,
            BattleId = _BATTLE_ID,
            CurrentRoundNumber = 1,
            TurnQueueParticipants = [new TurnQueueParticipant { PlayerId = _PLAYER_ID, TurnOrder = 1, IsActiveInLane = true, Status = TurnQueueParticipantStatus.TakingTurn }]
        });
        context.BattleUnits.AddRange(BuildPiece(1, tileId: 100), BuildPiece(2, tileId: 100), BuildPiece(3, tileId: 101, groupNumber: 1), BuildPiece(4, tileId: null, groupNumber: 2));

        await context.SaveChangesAsync();
    }

    [Test, Description("Naming any piece changes its whole group for free, from any mode to any other, and leaves the Command and its other groups alone.")]
    public async Task ShouldChangeOnlyTheNamedGroupAsync([Values] MovementMode from, [Values] MovementMode to, [Values(501, 502)] int namedId)
    {
        await ChangePiecesAsync(piece => piece.MovementMode = from);

        ServiceResultBase result = await HandleAsync(namedId, to);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent), () => string.Join("; ", result.Errors));
            Assert.That(await ReadModesAsync(), Is.EqualTo(new[] { to, to, from, from }));
            Assert.That(await context.BattleUnits.Select(piece => piece.BattleMovementRemaining).ToListAsync(), Is.All.EqualTo(_MOVEMENT));
            Assert.That((await context.Commands.SingleAsync()).MovementMode, Is.EqualTo(MovementMode.Normal));
        }
    }

    [Test, Description("A conspicuous Unit stops only Stealth, only for its own group, and only while it has troops.")]
    public async Task ShouldRefuseStealthOnlyToAConspicuousGroupAsync([Values] ConspicuousUnit conspicuousUnit, [Values] MovementMode to)
    {
        int conspicuousId = conspicuousUnit == ConspicuousUnit.InAnotherGroup ? 503 : 502;

        await ChangePiecesAsync(piece =>
        {
            if (piece.Id == conspicuousId)
            {
                piece.UnitInstance.UnitTemplateId = _CONSPICUOUS_TEMPLATE_ID;
                piece.HealthyCount = conspicuousUnit == ConspicuousUnit.InTheGroupWithNoTroops ? 0 : piece.HealthyCount;
            }
        });

        ServiceResultBase result = await HandleAsync(501, to);

        Assert.That(result.HasSucceeded, Is.EqualTo(to != MovementMode.Stealth || conspicuousUnit != ConspicuousUnit.InTheGroup));
    }

    [TestCase(504, MovementMode.Stealth, _PLAYER_ID, ServiceResultStatus.GenericError, Description = "A waiting group shares its Command's mode until it is deployed.")]
    [TestCase(501, (MovementMode)99, _PLAYER_ID, ServiceResultStatus.GenericError, Description = "A mode that does not exist is refused.")]
    [TestCase(501, MovementMode.Stealth, _OTHER_PLAYER_ID, ServiceResultStatus.Forbidden, Description = "Only the owner changes a group.")]
    [TestCase(1, MovementMode.Stealth, _PLAYER_ID, ServiceResultStatus.NotFound, Description = "A Unit's own id is not its id in the battle.")]
    public async Task ShouldRefuseAsync(int battleUnitId, MovementMode to, int playerId, ServiceResultStatus expectedStatus)
    {
        ServiceResultBase result = await HandleAsync(battleUnitId, to, playerId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(await ReadModesAsync(), Is.All.EqualTo(MovementMode.Normal));
        }
    }

    [Test, Description("A mode is changed only during its owner's battle turn.")]
    public async Task ShouldRefuseOutsideThePlayersBattleTurnAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            (await context.TurnQueueParticipants.SingleAsync()).Status = TurnQueueParticipantStatus.Pending;
            await context.SaveChangesAsync();
        }

        ServiceResultBase result = await HandleAsync(501, MovementMode.Stealth);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Errors, Is.EqualTo(new[] { "You can only change a movement mode during your own battle turn." }));
            Assert.That(await ReadModesAsync(), Is.All.EqualTo(MovementMode.Normal));
        }
    }

    private Task<ServiceResultBase> HandleAsync(int battleUnitId, MovementMode to, int playerId = _PLAYER_ID)
    {
        return new SetBattleMovementModeHandler(NullLogger<SetBattleMovementModeHandler>.Instance, DbFactory)
            .Handle(new SetBattleMovementModeRequest(_GAME_ID, playerId, battleUnitId, to), CancellationToken.None);
    }

    private async Task ChangePiecesAsync(Action<BattleUnit> change)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        (await context.BattleUnits.Include(piece => piece.UnitInstance).ToListAsync()).ForEach(change);
        await context.SaveChangesAsync();
    }

    private async Task<MovementMode[]> ReadModesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.BattleUnits.OrderBy(piece => piece.Id).Select(piece => piece.MovementMode).ToArrayAsync();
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

    private static BattleUnit BuildPiece(int unitId, int? tileId, int? groupNumber = null)
    {
        return new BattleUnit
        {
            Id = unitId + 500,
            BattleId = _BATTLE_ID,
            BattleGroupNumber = groupNumber,
            BattleMapTileId = tileId,
            Size = 50,
            HealthyCount = 50,
            BattleMovementRemaining = _MOVEMENT,
            UnitInstance = TestUnits.WithCommand(
                new UnitInstance
                {
                    Id = unitId,
                    GameId = _GAME_ID,
                    PlayerId = _PLAYER_ID,
                    BattleId = _BATTLE_ID,
                    UnitTemplateId = _PLAIN_TEMPLATE_ID,
                    InitialStrength = 50,
                    HealthyCount = 50
                },
                _COMMAND_ID)
        };
    }
}
