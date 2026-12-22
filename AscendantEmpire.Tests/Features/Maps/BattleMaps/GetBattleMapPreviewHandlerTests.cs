using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Tests for the Map Editor's Battle Map preview: what it returns, and what it refuses.
/// </summary>
[TestFixture]
internal class GetBattleMapPreviewHandlerTests : InMemoryTestBase
{
    private const int _MAP_WIDTH = 3;
    private const int _MAP_HEIGHT = 2;
    private const int _SIZE = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE;

    private int _mapId;

    [SetUp]
    public async Task SeedMapAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        CampaignMapGalleryIndex index = new() { MapName = "Preview Map", Width = _MAP_WIDTH, Height = _MAP_HEIGHT, Status = "Ready", PropertiesJson = "{}" };
        CampaignBiome biome = await context.CampaignBiomes.SingleOrDefaultAsync(row => row.BiomeTypeId == BiomeType.Grassland)
            ?? new CampaignBiome { BiomeTypeId = BiomeType.Grassland, Name = "Grassland", MapEditorHtmlColor = "#90ee90", MovementCost = 1, IsTraversable = true };
        CampaignGeography geography = await context.CampaignGeographies.SingleOrDefaultAsync(row => row.CampaignMapGeographyTypeId == CampaignMapGeographyType.Flat)
            ?? new CampaignGeography
            {
                CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                Name = "Flat",
                MovementCost = 1,
                IsWater = false,
                IsTraversable = true,
                MapEditorIcon = null,
                IsPaintableOnCampaignMap = true
            };

        context.CampaignMapGallery.AddRange(Enumerable.Range(0, _MAP_WIDTH * _MAP_HEIGHT).Select(position => new CampaignMapGallery
        {
            CampaignMapGalleryId = position + 1,
            CampaignMapGalleryIndexId = index.Id,
            XCoord = position % _MAP_WIDTH,
            YCoord = position / _MAP_WIDTH,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Biome = biome,
            Geography = geography,
            Index = index
        }));

        await context.SaveChangesAsync();

        _mapId = index.Id;
    }

    private async Task<ServiceResult<DTBattleMapPreview>> PreviewAsync(int x = 1, int y = 1, long seed = 1, int size = _SIZE, int? mapId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        GetBattleMapPreviewHandler handler = new(NullLogger<GetBattleMapPreviewHandler>.Instance, context, TestGameSettings.Create());

        return await handler.Handle(new GetBattleMapPreviewRequest(mapId ?? _mapId, x, y, seed, size), CancellationToken.None);
    }

    [Test, Description("Every tile comes back once, row by row, which is the order the editor lays its grid out in.")]
    public async Task PreviewReturnsEveryTileInRowOrderAsync()
    {
        ServiceResult<DTBattleMapPreview> result = await PreviewAsync();

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        IEnumerable<(int, int)> expected = Enumerable.Range(0, _SIZE * _SIZE).Select(index => (index % _SIZE, index / _SIZE));

        Assert.That(result.SuccessValue!.Size, Is.EqualTo(_SIZE));
        Assert.That(result.SuccessValue.Tiles.Select(tile => (tile.X, tile.Y)), Is.EqualTo(expected));
    }

    [TestCase(TestGameSettings.MINIMUM_BATTLE_MAP_SIZE - TestGameSettings.BATTLE_MAP_SIZE_INCREMENT, Description = "A size below the minimum is refused, as it is for a game.")]
    [TestCase(TestGameSettings.MAXIMUM_BATTLE_MAP_SIZE + TestGameSettings.BATTLE_MAP_SIZE_INCREMENT, Description = "A size above the maximum is refused, as it is for a game.")]
    [TestCase(TestGameSettings.MINIMUM_BATTLE_MAP_SIZE + 1, Description = "A size off the increment is refused, since no game could have it.")]
    public async Task SizeOutsideTheConfiguredBoundsIsRefusedAsync(int size)
    {
        ServiceResult<DTBattleMapPreview> result = await PreviewAsync(size: size);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
        Assert.That(result.Errors, Is.Not.Empty);
    }

    [Test, Description("A map that does not exist is reported as not found.")]
    public async Task UnknownMapIsNotFoundAsync()
    {
        ServiceResult<DTBattleMapPreview> result = await PreviewAsync(mapId: _mapId + 1);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [TestCase(-1, 0, Description = "A tile left of the map is not found.")]
    [TestCase(_MAP_WIDTH, 0, Description = "A tile right of the map is not found.")]
    [TestCase(0, _MAP_HEIGHT, Description = "A tile below the map is not found.")]
    public async Task TileOffTheMapIsNotFoundAsync(int x, int y)
    {
        ServiceResult<DTBattleMapPreview> result = await PreviewAsync(x: x, y: y);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("A seed too large for a JavaScript number comes back digit for digit, because it travels as text.")]
    public async Task SeedIsReturnedExactlyAsync()
    {
        ServiceResult<DTBattleMapPreview> result = await PreviewAsync(seed: 9007199254740993);

        Assert.That(result.SuccessValue!.Seed, Is.EqualTo("9007199254740993"));
    }
}
