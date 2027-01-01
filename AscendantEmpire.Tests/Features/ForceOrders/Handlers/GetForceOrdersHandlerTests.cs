using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="GetForceOrdersHandler"/>.
/// </summary>
[TestFixture]
internal class GetForceOrdersHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _COMMAND_ID = 10;
    private const int _OTHER_COMMAND_ID = 20;

    [Test, Description("Orders belong to the Command, so asking about any Unit in it finds all of them and none of another Command's.")]
    public async Task ShouldReturnTheOrdersOfTheUnitsCommandAsync([Values(1, 3)] int unitCount)
    {
        UnitInstance[] units = [.. Enumerable.Range(0, unitCount).Select(_ => NewUnit(_COMMAND_ID))];
        ForceOrder[] orders = [NewOrder(_COMMAND_ID), NewOrder(_COMMAND_ID)];

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.Commands.AddRange(NewCommand(_COMMAND_ID), NewCommand(_OTHER_COMMAND_ID));
            seed.UnitInstances.AddRange([.. units, NewUnit(_OTHER_COMMAND_ID)]);
            seed.ForceOrders.AddRange([.. orders, NewOrder(_OTHER_COMMAND_ID)]);

            await seed.SaveChangesAsync();
        }

        var handler = new GetForceOrdersHandler(NullLogger<GetForceOrdersHandler>.Instance, DbFactory);

        foreach (UnitInstance unit in units)
        {
            var result = await handler.Handle(new GetForceOrdersRequest(GameId: _GAME_ID, PlayerId: _PLAYER_ID, UnitInstanceId: unit.Id), CancellationToken.None);

            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.Select(order => order.Id), Is.EquivalentTo(orders.Select(order => order.Id)));
            Assert.That(result.SuccessValue!.Select(order => order.CommandId), Is.All.EqualTo(_COMMAND_ID));
        }
    }

    private static Command NewCommand(int commandId)
    {
        return new Command { Id = commandId, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID };
    }

    private static UnitInstance NewUnit(int commandId)
    {
        return TestUnits.WithCommand(new UnitInstance { GameId = _GAME_ID, PlayerId = _PLAYER_ID }, commandId);
    }

    private static ForceOrder NewOrder(int commandId)
    {
        return new ForceOrder { GameId = _GAME_ID, CommandId = commandId };
    }
}
