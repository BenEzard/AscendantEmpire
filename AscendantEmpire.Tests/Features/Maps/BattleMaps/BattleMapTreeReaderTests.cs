using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Tests for <see cref="BattleMapTreeReader"/>: which timber a Battle Map's trees are worked out from.
/// </summary>
/// <remarks>
/// On the in-memory tier, since every read is ordinary LINQ. Two Games are seeded on small Forest maps that do not wrap, and every test reads the centre tile of the first with a
/// Battle Map that is Forest throughout.
/// </remarks>
[TestFixture]
internal class BattleMapTreeReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _OTHER_GAME_ID = 2;
    private const int _MAP_OFFSET = 100;
    private const int _OTHER_MAP_OFFSET = 500;
    private const int _MAP_LENGTH = 3;
    private const int _CENTRE_POSITION = 4;
    private const int _CENTRE_TILE_ID = _MAP_OFFSET + _CENTRE_POSITION;

    private const int _SIZE = 18;
    private const int _INNER = 14;
    private const int _BORDER = 2;

    private const long _CEILING = 1_000_000;
    private const long _GENERATION_SEED = 7;
    private const string _PROPERTIES_JSON = """{"seed":"5"}""";
    private const int _OAK_ASSET_ID = 1;
    private const int _PINE_ASSET_ID = 2;

    private static readonly BiomeType[] _FOREST = [.. Enumerable.Repeat(BiomeType.Forest, _SIZE * _SIZE)];

    private BattleMapTreeReader _reader = null!;

    [SetUp]
    public async Task SeedGamesAsync()
    {
        _reader = new BattleMapTreeReader(NullLogger<BattleMapTreeReader>.Instance, new MapResourceRegenerationReader());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        CampaignMapGalleryIndex gallery = new() { MapName = "Tree Map", Width = _MAP_LENGTH, Height = _MAP_LENGTH, Status = "Ready", PropertiesJson = _PROPERTIES_JSON };
        context.CampaignMapGalleryIndex.Add(gallery);
        await context.SaveChangesAsync();

        CampaignBiome forest = new() { BiomeTypeId = BiomeType.Forest, Name = "Forest", MovementCost = 1, IsTraversable = true, MapEditorHtmlColor = "#228b22" };
        CampaignGeography flat = new()
        {
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Name = "Flat",
            MovementCost = 1,
            IsWater = false,
            IsTraversable = true,
            MapEditorIcon = null,
            IsPaintableOnCampaignMap = true
        };

        context.GameIndex.AddRange(NewGame(_GAME_ID, _MAP_OFFSET, gallery.Id), NewGame(_OTHER_GAME_ID, _OTHER_MAP_OFFSET, gallery.Id));

        for (int position = 0; position < _MAP_LENGTH * _MAP_LENGTH; position++)
        {
            context.CampaignMaps.AddRange(NewTile(_GAME_ID, _MAP_OFFSET, position, forest, flat), NewTile(_OTHER_GAME_ID, _OTHER_MAP_OFFSET, position, forest, flat));
        }

        await context.SaveChangesAsync();
    }

    private static GameIndex NewGame(int gameId, int mapOffset, int galleryId)
    {
        return new GameIndex
        {
            Id = gameId,
            CampaignMapIndexId = galleryId,
            GameName = $"Tree Game {gameId}",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = _GENERATION_SEED,
            BattleMapSize = _SIZE,
            CampaignMapOffsetId = mapOffset,
            MapWidth = _MAP_LENGTH,
            MapHeight = _MAP_LENGTH
        };
    }

    private static CampaignMap NewTile(int gameId, int mapOffset, int position, CampaignBiome biome, CampaignGeography geography)
    {
        return new CampaignMap
        {
            CampaignMapId = mapOffset + position,
            GameId = gameId,
            XCoord = position % _MAP_LENGTH,
            YCoord = position / _MAP_LENGTH,
            BiomeTypeId = biome.BiomeTypeId,
            CampaignMapGeographyTypeId = geography.CampaignMapGeographyTypeId,
            SouthRiver = RiverWidth.None,
            EastRiver = RiverWidth.None,
            Biome = biome,
            Geography = geography,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        };
    }

    /// <summary>
    /// A renewable Distribution type that grows in Forest, up to <see cref="_CEILING"/> unless a Geography says otherwise.
    /// </summary>
    private static async Task<int> AddTypeAsync(AscendantEmpireContext context, string code, long? hillyCeiling = null)
    {
        MapResourceCategory category = new() { Code = $"{code}-category", DisplayName = "Category", SortOrder = 1 };
        context.MapResourceCategories.Add(category);
        await context.SaveChangesAsync();

        List<MapResourceHabitat> habitats = [new() { BiomeTypeId = BiomeType.Forest, MaximumQuantity = _CEILING, GrowthPercentage = 0.1m }];

        if (hillyCeiling is not null)
        {
            habitats.Add(new()
            {
                BiomeTypeId = BiomeType.Forest,
                CampaignMapGeographyTypeId = CampaignMapGeographyType.Hilly,
                MaximumQuantity = hillyCeiling,
                GrowthPercentage = 0.1m
            });
        }

        MapResourceType type = new()
        {
            Code = code,
            DisplayName = code,
            MapResourceCategoryId = category.Id,
            SortOrder = 1,
            IsRenewable = true,
            IsDistribution = true,
            ExtractionMethod = ExtractionMethod.Gather,
            DiscoveryLikelihood = 1m,
            Habitats = habitats
        };

        context.MapResourceTypes.Add(type);
        await context.SaveChangesAsync();

        return type.Id;
    }

    private static async Task AddInstanceAsync(
        AscendantEmpireContext context,
        int typeId,
        IReadOnlyCollection<(int AssetId, long Amount)> amounts,
        int tileId = _CENTRE_TILE_ID,
        int gameId = _GAME_ID)
    {
        MapResourceInstance instance = new() { GameId = gameId, CampaignMapId = tileId, MapResourceTypeId = typeId, Slot = MapResourceInstance.MIN_SLOT, CreatedOnRound = 1 };
        context.MapResourceInstances.Add(instance);
        await context.SaveChangesAsync();

        context.MapResourceInstanceAmounts.AddRange(amounts.Select(amount => new MapResourceInstanceAmount
        {
            GameId = gameId,
            MapResourceInstanceId = instance.Id,
            AssetId = amount.AssetId,
            Amount = amount.Amount
        }));

        await context.SaveChangesAsync();
    }

    private async Task<bool[]> ReadCentreAsync(AscendantEmpireContext context, BiomeType[]? biomes = null)
    {
        BiomeType[] read = biomes ?? _FOREST;
        ServiceResult<IReadOnlyList<bool>> result = await _reader.GetTreesAsync(context, _GAME_ID, _CENTRE_TILE_ID, read, [.. read.Select(LandscapeSubBiomes.GetPlain)]);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
        Assert.That(result.SuccessValue, Has.Count.EqualTo(_SIZE * _SIZE));

        return [.. result.SuccessValue!];
    }

    /// <summary>
    /// Whether a battle tile lies on the centre campaign tile itself, rather than on the border shared with its neighbours.
    /// </summary>
    private static bool IsInside(int position)
    {
        int x = position % _SIZE;
        int y = position / _SIZE;

        return x >= _BORDER && x < _SIZE - _BORDER && y >= _BORDER && y < _SIZE - _BORDER;
    }

    private static bool[] Inside(bool[] trees)
    {
        return [.. trees.Where((_, position) => IsInside(position))];
    }

    [Test, Description("A tile's timber is split between its woods, and all of them count towards how full it is.")]
    public async Task ShouldAddUpEveryWoodOnTheTileAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int timberId = await AddTypeAsync(context, MapResourceTypeCodes.TIMBER);
        await AddInstanceAsync(context, timberId, [(_OAK_ASSET_ID, _CEILING / 2), (_PINE_ASSET_ID, _CEILING / 2)]);

        Assert.That(Inside(await ReadCentreAsync(context)), Is.All.True);
    }

    [Test, Description("A wooded neighbour with no timber counts as felled, or a full forest would put its trees on that neighbour's ground.")]
    public async Task ShouldUseTheTilesOwnTimberAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int timberId = await AddTypeAsync(context, MapResourceTypeCodes.TIMBER);
        await AddInstanceAsync(context, timberId, [(_OAK_ASSET_ID, _CEILING)]);

        bool[] trees = await ReadCentreAsync(context);

        Assert.That(trees.Where((_, position) => !IsInside(position)), Has.None.True);
    }

    [Test, Description("Trees follow the felling order of the same landscape seed the Battle Map was made from.")]
    public async Task ShouldMatchTheFellingOrderAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int timberId = await AddTypeAsync(context, MapResourceTypeCodes.TIMBER);
        await AddInstanceAsync(context, timberId, [(_OAK_ASSET_ID, _CEILING * 4 / 10)]);

        long seed = BattleMapSeed.Combine(_PROPERTIES_JSON, _GENERATION_SEED);
        CampaignMapGeometry geometry = new(_MAP_OFFSET, _MAP_LENGTH, _MAP_LENGTH, WrapsHorizontally: false, WrapsVertically: false);
        int firstCell = _INNER - _BORDER;
        bool[] expected = [.. Enumerable.Range(0, _SIZE * _SIZE)
            .Where(IsInside)
            .Select(position => LandscapeTrees.GetFellingPlace(seed, firstCell + (position % _SIZE), firstCell + (position / _SIZE), _INNER, geometry) < 0.4)];

        Assert.That(Inside(await ReadCentreAsync(context)), Is.EqualTo(expected));
    }

    [Test, Description("How full a tile is depends on the ceiling for its own Geography, where the catalogue has one.")]
    public async Task ShouldPreferTheHabitatForTheGeographyAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        CampaignMap centre = await context.CampaignMaps.SingleAsync(tile => tile.CampaignMapId == _CENTRE_TILE_ID);
        centre.CampaignMapGeographyTypeId = CampaignMapGeographyType.Hilly;
        await context.SaveChangesAsync();

        int timberId = await AddTypeAsync(context, MapResourceTypeCodes.TIMBER, hillyCeiling: _CEILING / 2);
        await AddInstanceAsync(context, timberId, [(_OAK_ASSET_ID, _CEILING / 2)]);

        Assert.That(Inside(await ReadCentreAsync(context)), Is.All.True);
    }

    [Test, Description("A tile felled bare keeps its amount rows at 0, and shows no trees.")]
    public async Task ShouldShowNoTreesOnceFelledAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int timberId = await AddTypeAsync(context, MapResourceTypeCodes.TIMBER);
        await AddInstanceAsync(context, timberId, [(_OAK_ASSET_ID, 0), (_PINE_ASSET_ID, 0)]);

        Assert.That(await ReadCentreAsync(context), Has.None.True);
    }

    [Test, Description("A wooded tile whose resource slots were full when the game began has no timber, and is shown bare rather than failing.")]
    public async Task ShouldShowNoTreesWithoutATimberInstanceAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await AddTypeAsync(context, MapResourceTypeCodes.TIMBER);

        Assert.That(await ReadCentreAsync(context), Has.None.True);
    }

    [Test, Description("A database seeded without the Map Resources catalogue has no Timber type, which must not stop a Battle Map loading.")]
    public async Task ShouldShowNoTreesWhenTimberIsNotInTheCatalogueAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await ReadCentreAsync(context), Has.None.True);
    }

    [Test, Description("Only this Game's Timber grows trees, not another resource on the tile or the same tile in another Game.")]
    public async Task ShouldIgnoreOtherResourcesAndGamesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int timberId = await AddTypeAsync(context, MapResourceTypeCodes.TIMBER);
        int otherTypeId = await AddTypeAsync(context, "Resin");
        await AddInstanceAsync(context, otherTypeId, [(_OAK_ASSET_ID, _CEILING)]);
        await AddInstanceAsync(context, timberId, [(_OAK_ASSET_ID, _CEILING)], tileId: _OTHER_MAP_OFFSET + _CENTRE_POSITION, gameId: _OTHER_GAME_ID);

        Assert.That(await ReadCentreAsync(context), Has.None.True);
    }

    [Test, Description("Barren ground on a full forest tile stays bare.")]
    public async Task ShouldLeaveBarrenGroundBareAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int timberId = await AddTypeAsync(context, MapResourceTypeCodes.TIMBER);
        await AddInstanceAsync(context, timberId, [(_OAK_ASSET_ID, _CEILING)]);

        Assert.That(await ReadCentreAsync(context, [.. Enumerable.Repeat(BiomeType.Desert, _SIZE * _SIZE)]), Has.None.True);
    }

    [Test, Description("A Battle Map of open ground shows its clusters of trees from the landscape seed, though the catalogue has no Timber.")]
    public async Task ShouldShowClustersOnOpenGroundAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        BiomeType[] grassland = [.. Enumerable.Repeat(BiomeType.Grassland, _SIZE * _SIZE)];
        long seed = BattleMapSeed.Combine(_PROPERTIES_JSON, _GENERATION_SEED);
        CampaignMapGeometry geometry = new(_MAP_OFFSET, _MAP_LENGTH, _MAP_LENGTH, WrapsHorizontally: false, WrapsVertically: false);
        int firstCell = _INNER - _BORDER;
        bool[] expected = [.. Enumerable.Range(0, _SIZE * _SIZE)
            .Select(position => LandscapeTreeClusters.HasTree(seed, firstCell + (position % _SIZE), firstCell + (position / _SIZE), _INNER, geometry, BiomeType.Grassland))];

        Assert.That(expected, Has.Some.True, "The seed puts at least one cluster on the map.");
        Assert.That(await ReadCentreAsync(context, grassland), Is.EqualTo(expected));
    }

    [TestCase(9_999, Description = "A tile that does not exist is reported as not found.")]
    [TestCase(_OTHER_MAP_OFFSET + _CENTRE_POSITION, Description = "Another Game's tile is reported as not found, rather than read with this Game's seed.")]
    public async Task ShouldReportAMissingTileAsync(int campaignMapId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<IReadOnlyList<bool>> result = await _reader.GetTreesAsync(context, _GAME_ID, campaignMapId, _FOREST, [.. _FOREST.Select(LandscapeSubBiomes.GetPlain)]);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }
}
