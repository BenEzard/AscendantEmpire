using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Proves <see cref="BattleMapTreeReader"/>'s timber queries run on SQL Server.
/// </summary>
/// <remarks>
/// Which timber counts is covered in-memory by <see cref="BattleMapTreeReaderTests"/>. The in-memory provider accepts joins and groupings that SQL Server refuses, so the two ends of the
/// range are read here as well.
/// </remarks>
[TestFixture]
internal class BattleMapTreeReaderPersistenceTests : GameSqlServerTestBase
{
    private const int _MAP_LENGTH = 3;
    private const int _SIZE = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE;
    private const int _BORDER = 2;
    private const long _CEILING = 1_000_000;

    private int _gameId;
    private int _centreTileId;

    [SetUp]
    public async Task SetUpForestGameAsync()
    {
        await SeedGameAsync(mapWidth: _MAP_LENGTH, mapHeight: _MAP_LENGTH, numberOfPlayers: 2);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            (await seed.CampaignMapGalleryIndex.SingleAsync(index => index.Id == _galleryIndexId)).PropertiesJson = """{"seed":"5"}""";

            if (!await seed.CampaignBiomes.AnyAsync(biome => biome.BiomeTypeId == BiomeType.Forest))
            {
                seed.CampaignBiomes.Add(new CampaignBiome { BiomeTypeId = BiomeType.Forest, Name = "Forest", MapEditorHtmlColor = "#228b22", MovementCost = 1, IsTraversable = true });
            }

            await seed.SaveChangesAsync();
        }

        ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Tree Game", NumberOfPlayers: 2, BattleMapSize: _SIZE, GenerationSeed: 7),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        _gameId = setupResult.SuccessValue;

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await context.CampaignMaps.Where(tile => tile.GameId == _gameId).ExecuteUpdateAsync(set => set.SetProperty(tile => tile.BiomeTypeId, BiomeType.Forest));

        _centreTileId = await context.CampaignMaps
            .Where(tile => tile.GameId == _gameId && tile.XCoord == 1 && tile.YCoord == 1)
            .Select(tile => tile.CampaignMapId)
            .SingleAsync();
    }

    [Test, Description("SQL Server adds up the tile's woods, so a forest at its ceiling stands on every tile of its own ground.")]
    public async Task ShouldAddUpTheTimberOnSqlServerAsync()
    {
        await AddTimberAsync(amountOfEachWood: _CEILING / 2);

        IReadOnlyList<bool> trees = await ReadCentreAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(trees.Where((_, position) => IsInside(position)), Has.All.True);
            Assert.That(trees.Where((_, position) => !IsInside(position)), Has.All.False, "The border belongs to neighbours with no timber.");
        }
    }

    [Test, Description("SQL Server reads a felled tile's rows as no timber, so it shows no trees.")]
    public async Task ShouldShowNoTreesOnceFelledOnSqlServerAsync()
    {
        await AddTimberAsync(amountOfEachWood: 0);

        Assert.That(await ReadCentreAsync(), Has.All.False);
    }

    private static bool IsInside(int position)
    {
        int x = position % _SIZE;
        int y = position / _SIZE;

        return x >= _BORDER && x < _SIZE - _BORDER && y >= _BORDER && y < _SIZE - _BORDER;
    }

    private async Task<IReadOnlyList<bool>> ReadCentreAsync()
    {
        BattleMapTreeReader reader = new(NullLogger<BattleMapTreeReader>.Instance, new MapResourceRegenerationReader());
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<IReadOnlyList<bool>> result = await reader.GetTreesAsync(
            context,
            _gameId,
            _centreTileId,
            [.. Enumerable.Repeat(BiomeType.Forest, _SIZE * _SIZE)],
            [.. Enumerable.Repeat(BattleMapBiomeType.Forest, _SIZE * _SIZE)]);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    private async Task AddTimberAsync(long amountOfEachWood)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        MapResourceCategory category = new() { Code = "timber-test", DisplayName = "Timber test", SortOrder = 1 };
        context.MapResourceCategories.Add(category);
        await context.SaveChangesAsync();

        MapResourceType timber = new()
        {
            Code = MapResourceTypeCodes.TIMBER,
            DisplayName = "Timber",
            MapResourceCategoryId = category.Id,
            SortOrder = 1,
            IsRenewable = true,
            IsDistribution = true,
            ExtractionMethod = ExtractionMethod.Gather,
            DiscoveryLikelihood = 1m,
            Habitats = [new() { BiomeTypeId = BiomeType.Forest, MaximumQuantity = _CEILING, GrowthPercentage = 0.1m }]
        };
        context.MapResourceTypes.Add(timber);
        await context.SaveChangesAsync();

        MapResourceInstance instance = new() { GameId = _gameId, CampaignMapId = _centreTileId, MapResourceTypeId = timber.Id, Slot = MapResourceInstance.MIN_SLOT, CreatedOnRound = 1 };
        context.MapResourceInstances.Add(instance);
        await context.SaveChangesAsync();

        // Any two Assets stand in for the woods: the reader adds up amounts and never looks at what they are.
        int[] assetIds = await context.Assets.OrderBy(asset => asset.Id).Select(asset => asset.Id).Take(2).ToArrayAsync();

        context.MapResourceInstanceAmounts.AddRange(assetIds.Select(assetId => new MapResourceInstanceAmount
        {
            GameId = _gameId,
            MapResourceInstanceId = instance.Id,
            AssetId = assetId,
            Amount = amountOfEachWood
        }));

        await context.SaveChangesAsync();
    }
}
