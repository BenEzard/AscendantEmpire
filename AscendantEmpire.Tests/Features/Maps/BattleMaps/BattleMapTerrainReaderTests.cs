using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.Extensions.Logging;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Tests for <see cref="BattleMapTerrainReader"/>: a finished battle map comes back whole and in order, and anything else as missing.
/// </summary>
[TestFixture]
internal class BattleMapTerrainReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _OTHER_GAME_ID = 2;
    private const int _CAMPAIGN_TILE_ID = 11;
    private const int _INDEX_ID = 21;
    private const int _FIRST_BATTLE_TILE_ID = 1_000;
    private const int _SIZE = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE;

    private IBattleMapTreeReader _treeReader = null!;
    private CapturingLogger<BattleMapTerrainReader> _logger = null!;
    private BattleMapTerrainReader _reader = null!;

    [SetUp]
    public void SetUpReader()
    {
        _treeReader = Substitute.For<IBattleMapTreeReader>();
        _treeReader.GetTreesAsync(
                Arg.Any<AscendantEmpireContext>(),
                _GAME_ID,
                _CAMPAIGN_TILE_ID,
                Arg.Any<IReadOnlyList<BiomeType>>(),
                Arg.Any<IReadOnlyList<BattleMapBiomeType>>(),
                Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyList<bool>>.Succeed([.. Enumerable.Range(0, _SIZE * _SIZE).Select(HasTree)]));

        _logger = new CapturingLogger<BattleMapTerrainReader>();
        _reader = new BattleMapTerrainReader(_logger, _treeReader);
    }

    [Test, Description("Tiles come back row by row whatever order they are stored in, because sight and trees are both worked out by position.")]
    public async Task ShouldReturnTilesRowByRowAsync()
    {
        await SeedAsync();
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<BattleMapTerrain> result = await _reader.GetAsync(context, _GAME_ID, x: 1, y: 1);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        BattleMapTerrain terrain = result.SuccessValue!;
        BattleMapTerrainTile[] expected = [.. Enumerable.Range(0, _SIZE * _SIZE).Select(position => new BattleMapTerrainTile(
            Id: _FIRST_BATTLE_TILE_ID + position,
            X: position % _SIZE,
            Y: position / _SIZE,
            BiomeTypeId: BiomeAt(position),
            BattleMapBiomeTypeId: GroundCoverAt(position),
            AltitudeLevel: position,
            HasTree: HasTree(position)))];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(terrain.CampaignMapId, Is.EqualTo(_CAMPAIGN_TILE_ID));
            Assert.That(terrain.BattleMapIndexId, Is.EqualTo(_INDEX_ID));
            Assert.That(terrain.Tiles, Is.EqualTo(expected));
            Assert.That(terrain.Grid.Size, Is.EqualTo(_SIZE));
            Assert.That(terrain.Grid.Altitudes, Is.EqualTo(expected.Select(tile => tile.AltitudeLevel)));
            Assert.That(terrain.Grid.Trees, Is.EqualTo(expected.Select(tile => tile.HasTree)));
        }

        await _treeReader.Received(1).GetTreesAsync(
            Arg.Any<AscendantEmpireContext>(),
            _GAME_ID,
            _CAMPAIGN_TILE_ID,
            Arg.Is<IReadOnlyList<BiomeType>>(biomes => biomes.SequenceEqual(expected.Select(tile => tile.BiomeTypeId))),
            Arg.Is<IReadOnlyList<BattleMapBiomeType>>(covers => covers.SequenceEqual(expected.Select(tile => tile.BattleMapBiomeTypeId))),
            Arg.Any<CancellationToken>());
    }

    [TestCase(_GAME_ID, 0, 0, MapCreationStatus.Complete, Description = "A tile nobody has fought on has no battle map.")]
    [TestCase(_GAME_ID, 1, 1, MapCreationStatus.Creating, Description = "A map still being generated is not ready to show.")]
    [TestCase(_GAME_ID, 99, 99, MapCreationStatus.Complete, Description = "A tile off the campaign map has no battle map.")]
    [TestCase(_OTHER_GAME_ID, 1, 1, MapCreationStatus.Complete, Description = "Another Game's battle map is never read.")]
    public async Task ShouldReportAMissingMapAsync(int gameId, int x, int y, MapCreationStatus status)
    {
        await SeedAsync(status);
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<BattleMapTerrain> result = await _reader.GetAsync(context, gameId, x, y);

        AssertNotFound(result);
    }

    [Test, Description("A map with tiles missing would put every later tile in the wrong place, so it is logged and treated as missing.")]
    public async Task ShouldTreatAMapWithTilesMissingAsMissingAsync()
    {
        await SeedAsync(tilesMissing: 1);
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<BattleMapTerrain> result = await _reader.GetAsync(context, _GAME_ID, x: 1, y: 1);

        AssertNotFound(result);
        Assert.That(_logger.Entries, Has.Some.Matches<CapturedLogEntry>(entry => entry.Level == LogLevel.Error));
    }

    [Test, Description("A map whose trees cannot be read exists, so it is a failure rather than a missing map.")]
    public async Task ShouldFailWhenTheTreesCannotBeReadAsync()
    {
        await SeedAsync();
        _treeReader.GetTreesAsync(
                Arg.Any<AscendantEmpireContext>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<IReadOnlyList<BiomeType>>(),
                Arg.Any<IReadOnlyList<BattleMapBiomeType>>(),
                Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyList<bool>>.NotFound("No gallery map."));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<BattleMapTerrain> result = await _reader.GetAsync(context, _GAME_ID, x: 1, y: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
        }
    }

    private static bool HasTree(int position) => position % 5 == 0;

    private static BiomeType BiomeAt(int position) => position % 3 == 0 ? BiomeType.Forest : BiomeType.Grassland;

    private static BattleMapBiomeType GroundCoverAt(int position) => position % 3 == 0 ? BattleMapBiomeType.Clearing : BattleMapBiomeType.TallGrass;

    private static void AssertNotFound(ServiceResult<BattleMapTerrain> result)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
            Assert.That(result.Errors, Is.EqualTo(new[] { BattleMapTerrain.NOT_FOUND_MESSAGE }));
        }
    }

    private async Task SeedAsync(MapCreationStatus status = MapCreationStatus.Complete, int tilesMissing = 0)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        List<BattleMap> tiles = [.. BattleMapTestData.NewBattleTiles(_INDEX_ID, _FIRST_BATTLE_TILE_ID, _SIZE, altitudeAt: position => position).Skip(tilesMissing).Reverse()];

        foreach (BattleMap tile in tiles)
        {
            tile.BiomeTypeId = BiomeAt(tile.AltitudeLevel);
            tile.BattleMapBiomeTypeId = GroundCoverAt(tile.AltitudeLevel);
        }

        context.GameIndex.AddRange(BattleMapTestData.NewGame(_GAME_ID, _SIZE), BattleMapTestData.NewGame(_OTHER_GAME_ID, _SIZE));
        context.CampaignMaps.AddRange(
            BattleMapTestData.NewCampaignTile(_GAME_ID, _CAMPAIGN_TILE_ID, x: 1, y: 1),
            BattleMapTestData.NewCampaignTile(_GAME_ID, _CAMPAIGN_TILE_ID + 1, x: 0, y: 0));
        context.BattleMapIndex.Add(BattleMapTestData.NewIndex(_INDEX_ID, _CAMPAIGN_TILE_ID, _FIRST_BATTLE_TILE_ID, status));
        context.BattleMap.AddRange(tiles);

        await context.SaveChangesAsync();
    }
}
