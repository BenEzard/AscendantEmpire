using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Domain.Entities.Games;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Game.Services;

/// <summary>
/// Tests the relationship step of game setup: every Player starts the Game having met nobody.
/// </summary>
/// <remarks>
/// Runs at the SqlServer tier because <c>SetupGameAsync</c> generates the campaign map with raw SQL, as the sibling setup fixtures do.
/// </remarks>
internal class PlayerRelationshipSetupTests : GameSqlServerTestBase
{
    [Test, Description("Each side of every pair gets its own unstamped row, since what one Player knows of another is recorded from their own side.")]
    public async Task ShouldStartEveryPairOfPlayersUnmetAsync()
    {
        await SeedGameAsync(mapWidth: 2, mapHeight: 2, numberOfPlayers: 3);

        SetupGameRequest request = new(GalleryMapId: _galleryIndexId, GameName: "Strangers", NumberOfPlayers: 3, BattleMapSize: 50, GenerationSeed: null);

        ServiceResultBase.ServiceResult<int> result = await _service.SetupGameAsync(request, CancellationToken.None);
        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int[] playerIds = await context.Players.Where(p => p.GameId == result.SuccessValue).Select(p => p.Id).ToArrayAsync();
        List<PlayerRelationship> relationships = await context.PlayerRelationships.Where(r => r.GameId == result.SuccessValue).ToListAsync();

        var expectedPairs = playerIds.SelectMany(playerId => playerIds.Where(otherId => otherId != playerId).Select(otherId => (playerId, otherId)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(relationships.Select(r => (r.PlayerId, r.OtherPlayerId)), Is.EquivalentTo(expectedPairs));
            Assert.That(relationships.Select(r => r.FirstContactRound), Is.All.Null);
        }
    }
}
