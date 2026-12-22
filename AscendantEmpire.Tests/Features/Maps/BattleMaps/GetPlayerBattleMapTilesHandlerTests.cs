using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Maps;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Tests for the list of campaign tiles whose battle map a Player can open.
/// </summary>
[TestFixture]
internal class GetPlayerBattleMapTilesHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _OTHER_GAME_ID = 2;
    private const int _PLAYER_ID = 5;
    private const int _OTHER_PLAYER_ID = 6;

    [Test, Description("A tile is listed once however many battle tiles the Player knows on it, in map order.")]
    public async Task ShouldListEachTileOnceAsync()
    {
        await SeedMapAsync(indexId: 1, x: 2, y: 1, playerId: _PLAYER_ID);
        await SeedMapAsync(indexId: 2, x: 1, y: 1, playerId: _PLAYER_ID);
        await SeedMapAsync(indexId: 3, x: 2, y: 0, playerId: _PLAYER_ID);

        Assert.That(await ReadAsync(), Is.EqualTo(new[] { (2, 0), (1, 1), (2, 1) }));
    }

    [TestCase(_GAME_ID, _OTHER_PLAYER_ID, Description = "Another Player's battle map is not listed, since that would show where they have fought.")]
    [TestCase(_OTHER_GAME_ID, _PLAYER_ID, Description = "A battle map in another Game is not listed.")]
    public async Task ShouldListOnlyThePlayersOwnAsync(int gameId, int playerId)
    {
        await SeedMapAsync(indexId: 1, x: 2, y: 1, playerId: playerId, gameId: gameId);

        Assert.That(await ReadAsync(), Is.Empty);
    }

    [Test, Description("A map still being generated cannot be opened, so it is not offered.")]
    public async Task ShouldLeaveOutAnUnfinishedMapAsync()
    {
        await SeedMapAsync(indexId: 1, x: 2, y: 1, playerId: _PLAYER_ID, status: MapCreationStatus.Creating);

        Assert.That(await ReadAsync(), Is.Empty);
    }

    [Test, Description("A Player who has not fought gets an empty list rather than an error.")]
    public async Task ShouldListNothingForAPlayerWhoHasNotFoughtAsync()
    {
        Assert.That(await ReadAsync(), Is.Empty);
    }

    private async Task<IEnumerable<(int X, int Y)>> ReadAsync()
    {
        ServiceResult<PlayerBattleMapTiles> result = await new GetPlayerBattleMapTilesHandler(DbFactory).Handle(new GetPlayerBattleMapTilesRequest(_GAME_ID, _PLAYER_ID), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!.Tiles.Select(tile => (tile.X, tile.Y));
    }

    private async Task SeedMapAsync(int indexId, int x, int y, int playerId, int gameId = _GAME_ID, MapCreationStatus status = MapCreationStatus.Complete)
    {
        const int battleTilesKnown = 3;
        int campaignTileId = indexId * 10;
        int firstBattleTileId = indexId * 100;

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignMaps.Add(BattleMapTestData.NewCampaignTile(gameId, campaignTileId, x, y));
        context.BattleMapIndex.Add(BattleMapTestData.NewIndex(indexId, campaignTileId, firstBattleTileId, status));
        context.PlayerBattleMaps.AddRange(Enumerable.Range(0, battleTilesKnown).Select(position => new PlayerBattleMap
        {
            PlayerId = playerId,
            GameId = gameId,
            BattleMapIndexId = indexId,
            BattleMapId = firstBattleTileId + position,
            XCoord = position,
            YCoord = 0
        }));

        await context.SaveChangesAsync();
    }
}
