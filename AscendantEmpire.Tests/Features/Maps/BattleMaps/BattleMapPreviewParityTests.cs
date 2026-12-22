using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.BattleMaps;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Checks the Map Editor's preview against the Battle Map a real game saves.
/// </summary>
/// <remarks>
/// Runs at the SqlServer tier because the game's side of the comparison bulk-copies its tiles.
/// </remarks>
[TestFixture]
internal class BattleMapPreviewParityTests : GameSqlServerTestBase
{
    private const int _SIZE = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE;
    private const long _GENERATION_SEED = 42;
    private const int _TILE_X = 1;
    private const int _TILE_Y = 1;

    [Test, Description("Given a game's seed and size, the preview is the very map that game fights on, and looking at it saves nothing.")]
    public async Task PreviewMatchesTheMapTheGameSavesAsync()
    {
        await SeedGameAsync(mapWidth: 4, mapHeight: 3, numberOfPlayers: 2);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            CampaignMapGalleryIndex galleryIndex = await seed.CampaignMapGalleryIndex.SingleAsync(index => index.Id == _galleryIndexId);
            galleryIndex.PropertiesJson = """{"seed":"123456789"}""";

            CampaignMapGallery galleryTile = await seed.CampaignMapGallery
                .SingleAsync(tile => tile.CampaignMapGalleryIndexId == _galleryIndexId && tile.XCoord == _TILE_X && tile.YCoord == _TILE_Y);
            galleryTile.EastRiver = RiverWidth.Medium;

            await seed.SaveChangesAsync();
        }

        ServiceResult<int> game = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Parity Game", NumberOfPlayers: 2, BattleMapSize: _SIZE, GenerationSeed: _GENERATION_SEED),
            CancellationToken.None);

        Assert.That(game.HasSucceeded, Is.True, () => string.Join("; ", game.Errors));

        ServiceProvider provider = new ServiceCollection()
            .AddSingleton(DbFactory)
            .AddScoped(_ => DbFactory.CreateDbContext())
            .AddSingleton(TestGameSettings.Create())
            .AddMediator(typeof(GetBattleMapPreviewRequest).Assembly)
            .AddLogging()
            .BuildServiceProvider();

        IMediator mediator = provider.GetRequiredService<IMediator>();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        CampaignMap campaignTile = await context.CampaignMaps.SingleAsync(tile => tile.GameId == game.SuccessValue && tile.XCoord == _TILE_X && tile.YCoord == _TILE_Y);

        Assert.That(campaignTile.EastRiver, Is.EqualTo(RiverWidth.Medium), "The game copied the river, or the comparison would not cover one.");

        ServiceResult<int> saved = await mediator.Send(new GenerateBattleMapRequest(game.SuccessValue, campaignTile.CampaignMapId));

        Assert.That(saved.HasSucceeded, Is.True, () => string.Join("; ", saved.Errors));

        int indexCount = await context.BattleMapIndex.CountAsync();
        int tileCount = await context.BattleMap.CountAsync();

        ServiceResult<DTBattleMapPreview> preview = await mediator.Send(new GetBattleMapPreviewRequest(_galleryIndexId, _TILE_X, _TILE_Y, _GENERATION_SEED, _SIZE));

        Assert.That(preview.HasSucceeded, Is.True, () => string.Join("; ", preview.Errors));

        List<BattleMap> savedTiles = await context.BattleMap.AsNoTracking().Where(tile => tile.BattleMapIndexId == saved.SuccessValue).OrderBy(tile => tile.Id).ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                preview.SuccessValue!.Tiles.Select(tile => (tile.X, tile.Y, tile.AltitudeLevel, tile.BiomeTypeId)),
                Is.EqualTo(savedTiles.Select(tile => (tile.XCoord, tile.YCoord, tile.AltitudeLevel, tile.BiomeTypeId))));
            Assert.That(await context.BattleMapIndex.CountAsync(), Is.EqualTo(indexCount));
            Assert.That(await context.BattleMap.CountAsync(), Is.EqualTo(tileCount));
        }
    }
}
