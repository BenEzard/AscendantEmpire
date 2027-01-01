using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Units;

/// <summary>
/// Pins that a <see cref="Command"/> and its Units read back together from a real database.
/// </summary>
[TestFixture]
internal class CommandMembershipTests : GameSqlServerTestBase
{
    [Test, Description("A Unit reads back under its Command, since vision and bonuses are defined by that membership.")]
    public async Task ShouldReadTheUnitBackUnderItsCommandWhenAttachedAsync()
    {
        await SeedGameAsync(mapWidth: 3, mapHeight: 3, numberOfPlayers: 2);

        ServiceResultBase.ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Command Membership Tests", NumberOfPlayers: 2, BattleMapSize: 50, GenerationSeed: null),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        int unitId;
        int commandId;

        await using (AscendantEmpireContext writeContext = await DbFactory.CreateDbContextAsync())
        {
            UnitInstance unit = await writeContext.UnitInstances.Where(u => u.GameId == setupResult.SuccessValue).OrderBy(u => u.Id).FirstAsync();
            unit.Command = new Command { GameId = unit.GameId, OwnerPlayerId = unit.PlayerId, CampaignMapTileId = unit.CampaignMapTileId };

            await writeContext.SaveChangesAsync();

            unitId = unit.Id;
            commandId = unit.CommandId;
        }

        await using AscendantEmpireContext readContext = await DbFactory.CreateDbContextAsync();

        Command reloaded = await readContext.Commands.Include(c => c.Units).SingleAsync(c => c.Id == commandId);

        Assert.That(reloaded.Units.Select(unit => unit.Id), Is.EqualTo(new[] { unitId }));
    }
}
