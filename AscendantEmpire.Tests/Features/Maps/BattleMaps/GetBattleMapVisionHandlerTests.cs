using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.BackendContracts.CampaignMaps.GetBattleMapVision;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Tests for the developer tool that shows what a Unit would see from any tile of a battle map.
/// </summary>
/// <remarks>
/// Nobody has a view of the seeded map, since the tool does not need one.
/// </remarks>
[TestFixture]
internal class GetBattleMapVisionHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _SIZE = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE;

    private readonly bool[] _trees = new bool[_SIZE * _SIZE];

    [SetUp]
    public void ClearTrees()
    {
        Array.Clear(_trees);
    }

    [Test, Description("The whole map comes back with its ground, and only the tiles seen from the chosen one are marked as watched.")]
    public async Task ShouldShowTheWholeMapAndMarkWhatIsSeenAsync()
    {
        await SeedAsync();

        BattleMapVision vision = (await ReadAsync()).SuccessValue!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(vision.Size, Is.EqualTo(_SIZE));
            Assert.That(vision.Range, Is.EqualTo(TestGameSettings.BATTLEFIELD_SIGHT_MULTIPLIER));
            Assert.That(vision.Tiles, Has.Count.EqualTo(_SIZE * _SIZE));
            Assert.That(vision.Tiles, Has.All.Property(nameof(BattleMapVisionTile.BiomeTypeId)).EqualTo(BiomeType.Grassland));
            Assert.That(vision.Tiles.Where(tile => tile.IsWatched), Has.All.Matches<BattleMapVisionTile>(tile => Math.Abs(tile.X - 9) <= vision.Range && Math.Abs(tile.Y - 9) <= vision.Range));
            Assert.That(vision.Tiles.Count(tile => tile.IsWatched), Is.EqualTo(((2 * vision.Range) + 1) * ((2 * vision.Range) + 1)));
        }
    }

    [Test, Description("The tool counts height and trees exactly as a Unit's own sight does, or it would be no use for checking the rules.")]
    public async Task ShouldUseTheSameRulesAsAUnitAsync()
    {
        const int viewer = (9 * _SIZE) + 9;
        int[] altitudes = [.. Enumerable.Range(0, _SIZE * _SIZE).Select(position => position == viewer ? 2 : position % 7 == 0 ? 3 : 0)];
        _trees[viewer - 2] = true;

        await SeedAsync(altitudeAt: position => altitudes[position]);

        BattleMapVision vision = (await ReadAsync()).SuccessValue!;
        int range = BattleFieldOfView.GetRange(sightRaw: 1_000, TestGameSettings.BATTLEFIELD_SIGHT_MULTIPLIER, altitudes[viewer]);
        BattleSight sight = BattleFieldOfView.GetSight(new BattleSightGrid(_SIZE, altitudes, _trees), viewer, range);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(vision.Range, Is.EqualTo(range));
            Assert.That(sight.Watched, Is.Not.EqualTo(sight.Explored), "The two have to differ to prove which one is marked.");
            Assert.That(vision.Tiles.Where(tile => tile.IsWatched).Select(tile => (tile.Y * _SIZE) + tile.X), Is.EqualTo(sight.Watched));
        }
    }

    [Test, Description("Checking the rules explores nothing for anybody.")]
    public async Task ShouldSaveNothingAsync()
    {
        await SeedAsync();
        await ReadAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.PlayerBattleMaps.AnyAsync(), Is.False);
    }

    [TestCase(-1, 0, 1, Description = "A battle tile left of the map is refused.")]
    [TestCase(_SIZE, 0, 1, Description = "A battle tile past the right edge is refused, rather than read as one on the next row.")]
    [TestCase(0, _SIZE, 1, Description = "A battle tile below the map is refused.")]
    [TestCase(0, 0, -1, Description = "Sight cannot be negative.")]
    [TestCase(0, 0, 1_001, Description = "Sight has a ceiling, well short of overflowing.")]
    public async Task ShouldRefuseBadInputAsync(int battleX, int battleY, int sight)
    {
        await SeedAsync();

        Assert.That((await ReadAsync(battleX: battleX, battleY: battleY, sight: sight)).StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
    }

    [Test, Description("A campaign tile with no battle map has nothing to check.")]
    public async Task ShouldReportAMissingMapAsync()
    {
        await SeedAsync();

        Assert.That((await ReadAsync(x: 0)).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    private async Task<ServiceResult<BattleMapVision>> ReadAsync(int x = 1, int battleX = 9, int battleY = 9, decimal sight = 1)
    {
        IBattleMapTreeReader treeReader = Substitute.For<IBattleMapTreeReader>();
        treeReader.GetTreesAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyList<BiomeType>>(), Arg.Any<IReadOnlyList<BattleMapBiomeType>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyList<bool>>.Succeed(_trees));

        GetBattleMapVisionHandler handler = new(DbFactory, new BattleMapTerrainReader(NullLogger<BattleMapTerrainReader>.Instance, treeReader), TestGameSettings.Create());

        return await handler.Handle(new GetBattleMapVisionRequest(_GAME_ID, x, Y: 1, battleX, battleY, sight), CancellationToken.None);
    }

    private async Task SeedAsync(Func<int, int>? altitudeAt = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.GameIndex.Add(BattleMapTestData.NewGame(_GAME_ID, _SIZE));
        context.CampaignMaps.Add(BattleMapTestData.NewCampaignTile(_GAME_ID, campaignMapId: 11, x: 1, y: 1));
        context.BattleMapIndex.Add(BattleMapTestData.NewIndex(id: 21, campaignMapId: 11, firstBattleTileId: 1_000));
        context.BattleMap.AddRange(BattleMapTestData.NewBattleTiles(battleMapIndexId: 21, firstBattleTileId: 1_000, _SIZE, altitudeAt));

        await context.SaveChangesAsync();
    }
}
