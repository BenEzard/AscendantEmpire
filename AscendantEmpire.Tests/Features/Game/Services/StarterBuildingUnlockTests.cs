using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Settlements;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Game.Services;

/// <summary>
/// Tests the building-unlock step of game setup.
/// </summary>
/// <remarks>
/// Runs at the SqlServer tier because <c>SetupGameAsync</c> generates the campaign map with raw SQL, as <see cref="StarterAssetUnlockTests"/> does.
/// </remarks>
internal class StarterBuildingUnlockTests : GameSqlServerTestBase
{
    [Test, Description("Every Player starts with exactly the starter buildings unlocked from round 0, with no obsolescence, and nothing else in the catalogue.")]
    public async Task SetupUnlocksTheStarterBuildingsForEveryPlayerAsync()
    {
        await SeedGameAsync(mapWidth: 2, mapHeight: 2, numberOfPlayers: 2);

        // A building outside the starter set, so the test can tell "the starters" from "the whole catalogue".
        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.Buildings.Add(new Building { Code = "locked", DisplayName = "Locked", ImagePath = "/locked.svg", MinSettlementTier = SettlementTier.Camp, MaxHitPoints = 1 });
            await seed.SaveChangesAsync();
        }

        ServiceResultBase.ServiceResult<int> result = await _service.SetupGameAsync(BuildRequest(numberOfPlayers: 2), CancellationToken.None);
        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        int[] playerIds = await verify.Players
            .Where(player => player.GameId == result.SuccessValue)
            .Select(player => player.Id)
            .ToArrayAsync();

        List<PlayerUnlockedBuilding> unlocks = await verify.PlayerUnlockedBuildings
            .Include(unlock => unlock.Building)
            .ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(playerIds, Has.Length.EqualTo(2));

            foreach (int playerId in playerIds)
            {
                Assert.That(
                    unlocks.Where(unlock => unlock.PlayerId == playerId).Select(unlock => unlock.Building.Code),
                    Is.EquivalentTo(GameSetupService.StarterBuildingCodes));
            }

            Assert.That(unlocks.Select(unlock => unlock.UnlockedOnRound), Is.All.Zero);
            Assert.That(unlocks.Select(unlock => unlock.ObsoleteOnRound), Is.All.Null);
        }
    }

    [Test, Description("An unseeded building catalogue fails setup, naming the missing codes and the seed to run.")]
    public async Task SetupFailsWhenTheBuildingCatalogueIsMissingAsync()
    {
        await SeedGameAsync(mapWidth: 2, mapHeight: 2, numberOfPlayers: 1);

        await using (AscendantEmpireContext strip = await DbFactory.CreateDbContextAsync())
        {
            await strip.Buildings.ExecuteDeleteAsync();
        }

        ServiceResultBase.ServiceResult<int> result = await _service.SetupGameAsync(BuildRequest(numberOfPlayers: 1), CancellationToken.None);

        string errors = string.Join("; ", result.Errors);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(errors, Does.Contain("Starter building(s) not found").And.Contain("Buildings database seed"));

            foreach (string code in GameSetupService.StarterBuildingCodes)
            {
                Assert.That(errors, Does.Contain(code));
            }
        }
    }

    private SetupGameRequest BuildRequest(int numberOfPlayers)
    {
        return new SetupGameRequest(
            GalleryMapId: _galleryIndexId,
            GameName: "Starter Buildings Game",
            NumberOfPlayers: numberOfPlayers,
            BattleMapSize: 50,
            GenerationSeed: null);
    }
}
