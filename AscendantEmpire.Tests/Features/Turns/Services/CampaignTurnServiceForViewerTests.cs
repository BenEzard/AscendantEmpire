using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Turns.Services;

/// <summary>
/// Tests for <see cref="Application.Features.Turns.Services.CampaignTurnService.GetCurrentCampaignTurnForViewerAsync"/>, the current Turn as one Player may see it.
/// </summary>
[TestFixture]
public class CampaignTurnServiceForViewerTests : CampaignTurnServiceTestBase
{
    [TestCase(null, "An Unknown People", Description = "The turn indicator is on screen all Turn long, so naming a stranger there would introduce them.")]
    [TestCase(2, "Faction 2", Description = "Somebody the Player has met is named as they always were.")]
    public async Task ShouldNameWhoseTurnItIsOnlyOnceTheyHaveBeenMetAsync(int? firstContactRound, string expectedName)
    {
        int gameId = await SeedGameWithPlayersAsync(_numberOfPlayers);
        await SeedCampaignTurnQueueAsync(gameId, TurnQueueParticipantStatus.Pending, TurnQueueParticipantStatus.TakingTurn);

        int[] playerIds = await GetPlayerIdsAsync(gameId);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.PlayerRelationships.Add(new PlayerRelationship { GameId = gameId, PlayerId = playerIds[0], OtherPlayerId = playerIds[1], FirstContactRound = firstContactRound });
            await context.SaveChangesAsync();
        }

        ServiceResultBase.ServiceResult<CurrentCampaignTurn> result = await Service.GetCurrentCampaignTurnForViewerAsync(gameId, playerIds[0]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue?.FactionName, Is.EqualTo(expectedName));
            Assert.That(result.SuccessValue?.PlayerId, Is.EqualTo(playerIds[1]));
        }
    }

    [Test, Description("A Player is no stranger to themselves, though nothing records them as met.")]
    public async Task ShouldNameTheViewerOnTheirOwnTurnAsync()
    {
        int gameId = await SeedGameWithPlayersAsync(_numberOfPlayers);
        await SeedCampaignTurnQueueAsync(gameId, TurnQueueParticipantStatus.TakingTurn, TurnQueueParticipantStatus.Pending);

        int[] playerIds = await GetPlayerIdsAsync(gameId);

        ServiceResultBase.ServiceResult<CurrentCampaignTurn> result = await Service.GetCurrentCampaignTurnForViewerAsync(gameId, playerIds[0]);

        Assert.That(result.SuccessValue?.FactionName, Is.EqualTo("Faction 1"));
    }

    private async Task<int[]> GetPlayerIdsAsync(int gameId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.Players.Where(player => player.GameId == gameId).OrderBy(player => player.Id).Select(player => player.Id).ToArrayAsync();
    }
}
