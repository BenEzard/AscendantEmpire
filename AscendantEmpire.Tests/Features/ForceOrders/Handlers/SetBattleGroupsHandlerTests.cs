using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="SetBattleGroupsHandler"/>: the groups a Command is left in for its Battle, and what is refused.
/// </summary>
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

    [Test, Description("Each group gets a number of its own, the first stays with the Command, and the Command and movement are untouched.")]
    public async Task ShouldDivideTheCommandForFreeAsync()
    {
        await AddUnitsAsync(BuildUnit(1), BuildUnit(2), BuildUnit(3), BuildUnit(4));

        ServiceResultBase result = await SetGroupsAsync([1, 3], [2], [4]);

        UnitInstance[] units = await ReadUnitsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
            Assert.That(units.Select(unit => unit.BattleGroupNumber), Is.EqualTo(new int?[] { null, 1, null, 2 }));
            Assert.That(units, Has.All.Matches<UnitInstance>(unit => unit.CommandId == _COMMAND_ID && unit.BattleMovementRemaining == 1_000));
        }
    }

    [Test, Description("A division can be undone: one group of everybody is the whole Command again.")]
    public async Task ShouldPutTheCommandBackTogetherAsync()
    {
        await AddUnitsAsync(BuildUnit(1, groupNumber: 2), BuildUnit(2, groupNumber: 1));

        await SetGroupsAsync([1, 2]);

        Assert.That((await ReadUnitsAsync()).Select(unit => unit.BattleGroupNumber), Is.All.Null);
    }

    [Test, Description("Once a group is deployed nobody still waiting can end up in it, whichever number it has.")]
    public async Task ShouldKeepTheWaitingUnitsOutOfDeployedGroupsAsync()
    {
        await AddUnitsAsync(BuildUnit(1, battleTileId: _BATTLE_TILE_ID), BuildUnit(2, groupNumber: 2, battleTileId: _BATTLE_TILE_ID), BuildUnit(3, groupNumber: 1), BuildUnit(4, groupNumber: 1));

        await SetGroupsAsync([3], [4]);

        Assert.That((await ReadUnitsAsync()).Select(unit => unit.BattleGroupNumber), Is.EqualTo(new int?[] { null, 2, 1, 3 }));
    }

    [Test, Description("A Unit with no troops left has nothing to deploy, so it is not asked for.")]
    public async Task ShouldNotAskForAWipedOutUnitAsync()
    {
        await AddUnitsAsync(BuildUnit(1), BuildUnit(2), BuildUnit(3, healthy: 0));

        ServiceResultBase result = await SetGroupsAsync([1], [2]);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
    }

    [TestCase("1", ServiceResultStatus.GenericError, Description = "Leaving out a waiting Unit could put it in a group nobody chose.")]
    [TestCase("1,2|3", ServiceResultStatus.GenericError, Description = "A deployed Unit can no longer be regrouped.")]
    [TestCase("1,2|1", ServiceResultStatus.GenericError, Description = "A Unit cannot be in two groups.")]
    [TestCase("1,2|", ServiceResultStatus.GenericError, Description = "A group with nobody in it could not be deployed.")]
    [TestCase("1,2|4", ServiceResultStatus.GenericError, Description = "A group never spans two Commands.")]
    [TestCase("5", ServiceResultStatus.GenericError, Description = "A Unit in no Command has nothing to divide.")]
    [TestCase("6", ServiceResultStatus.GenericError, Description = "Outside a Battle a Command is split on the campaign map instead.")]
    [TestCase("7", ServiceResultStatus.Forbidden, Description = "Only the owner divides a Command.")]
    [TestCase("99", ServiceResultStatus.NotFound, Description = "A Unit that is not in this game is reported missing.")]
    public async Task ShouldRefuseAsync(string groups, ServiceResultStatus expectedStatus)
    {
        await AddUnitsAsync(
            BuildUnit(1),
            BuildUnit(2),
            BuildUnit(3, battleTileId: _BATTLE_TILE_ID),
            BuildUnit(4, commandId: _OTHER_COMMAND_ID),
            BuildUnit(5, commandId: null),
            BuildUnit(6, commandId: 7, battleId: null),
            BuildUnit(7, commandId: 8, playerId: _OTHER_PLAYER_ID));

        ServiceResultBase result = await SetGroupsAsync([.. groups.Split('|').Select(group => group.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray())]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That((await ReadUnitsAsync()).Select(unit => unit.BattleGroupNumber), Is.All.Null);
        }
    }

    private Task<ServiceResultBase> SetGroupsAsync(params int[][] groups)
    {
        return new SetBattleGroupsHandler(NullLogger<SetBattleGroupsHandler>.Instance, DbFactory).Handle(new SetBattleGroupsRequest(_GAME_ID, _PLAYER_ID, groups), CancellationToken.None);
    }

    private async Task AddUnitsAsync(params UnitInstance[] units)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        context.UnitInstances.AddRange(units);
        await context.SaveChangesAsync();
    }

    private async Task<UnitInstance[]> ReadUnitsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.UnitInstances.AsNoTracking().OrderBy(unit => unit.Id).ToArrayAsync();
    }

    private static UnitInstance BuildUnit(
        int id,
        int? groupNumber = null,
        int? battleTileId = null,
        int? commandId = _COMMAND_ID,
        int? battleId = _BATTLE_ID,
        int playerId = _PLAYER_ID,
        int healthy = 50)
    {
        return new UnitInstance
        {
            Id = id,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CommandId = commandId,
            BattleId = battleId,
            BattleMapTileId = battleTileId,
            BattleGroupNumber = groupNumber,
            InitialStrength = 50,
            HealthyCount = healthy,
            BattleMovementRemaining = 1_000
        };
    }
}
