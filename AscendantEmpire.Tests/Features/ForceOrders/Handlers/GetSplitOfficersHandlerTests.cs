using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="GetSplitOfficersHandler"/>: whose officers it will show.
/// </summary>
[TestFixture]
internal class GetSplitOfficersHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _COMMAND_ID = 3;

    [Test, Description("Officers give away a Command's size, so anybody but its owner is told it does not exist, and the owner gets only that Command's.")]
    public async Task ShouldOnlyShowOfficersToTheCommandsOwnerAsync([Values] bool isOwner, [Values] bool isInGame, [Values] bool exists)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Commands.AddRange(
                new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, Officers = [new CommandOfficer { Id = 10, Level = 1 }] },
                new Command { Id = _COMMAND_ID + 1, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, Officers = [new CommandOfficer { Id = 11, Level = 1 }] });
            await context.SaveChangesAsync();
        }

        var handler = new GetSplitOfficersHandler(NullLogger<GetSplitOfficersHandler>.Instance, DbFactory);

        ServiceResult<SplitOfficers> result = await handler.Handle(
            new GetSplitOfficersRequest(isInGame ? _GAME_ID : _GAME_ID + 1, isOwner ? _PLAYER_ID : _PLAYER_ID + 1, exists ? _COMMAND_ID : _COMMAND_ID + 2),
            CancellationToken.None);

        if (isOwner && isInGame && exists)
        {
            Assert.That(result.SuccessValue!.Officers.Select(officer => officer.Id), Is.EqualTo(new[] { 10 }));
        }
        else
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
        }
    }
}
