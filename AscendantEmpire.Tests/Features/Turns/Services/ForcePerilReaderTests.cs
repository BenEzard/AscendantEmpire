using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Turns.Services;

/// <summary>
/// Tests which Forces the peril reader reports: wholly wounded, out of a Battle, and on a tile forecast not to feed them.
/// </summary>
/// <remarks>
/// In-memory: the reader's own query reads scalars off <see cref="UnitInstance"/> only. The forecast is substituted, since its arithmetic is the evaluator's and tested there.
/// </remarks>
[TestFixture]
internal class ForcePerilReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _HUNGRY_TILE_ID = 40;
    private const int _FED_TILE_ID = 41;

    private ITileSupportEvaluator _evaluator = null!;
    private ForcePerilReader _reader = null!;

    [SetUp]
    public void SetUpReader()
    {
        ISightDataReader sightDataReader = Substitute.For<ISightDataReader>();
        sightDataReader.GetGeometryAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns(new CampaignMapGeometry(CampaignMapOffsetId: 0, Width: 10, Height: 10, WrapsHorizontally: false, WrapsVertically: false));
        sightDataReader.GetTerrainAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<(int X, int Y), SightTerrain>());

        _evaluator = Substitute.For<ITileSupportEvaluator>();
        GivenSupport(TileSupportLevel.Insufficient);

        _reader = new ForcePerilReader(sightDataReader, _evaluator, NullLogger<ForcePerilReader>.Instance);
    }

    private void GivenSupport(TileSupportLevel hungryTileLevel)
    {
        IReadOnlyDictionary<int, TileSupport?> support = new Dictionary<int, TileSupport?>
        {
            [_HUNGRY_TILE_ID] = new TileSupport(hungryTileLevel, Turns: 0),
            [_FED_TILE_ID] = new TileSupport(TileSupportLevel.Plenty, Turns: 5)
        };

        _evaluator.EvaluateAsync(
                Arg.Any<AscendantEmpireContext>(),
                _GAME_ID,
                _PLAYER_ID,
                Arg.Any<IReadOnlyCollection<SightTerrain>>(),
                Arg.Any<CampaignMapGeometry>(),
                Arg.Any<IReadOnlyCollection<int>>(),
                Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyDictionary<int, TileSupport?>>.Succeed(support));
    }

    private async Task AddForceAsync(int id, int healthyCount, int injuredCount, int tileId = _HUNGRY_TILE_ID, int? battleMapTileId = null, int playerId = _PLAYER_ID)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(new UnitInstance
        {
            Id = id,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = tileId,
            BattleMapTileId = battleMapTileId,
            UnitTemplateId = 5,
            Name = "Alpha",
            InitialStrength = 10,
            HealthyCount = healthyCount,
            InjuredCount = injuredCount
        });

        await context.SaveChangesAsync();
    }

    private async Task<IReadOnlySet<int>> ReadAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await _reader.GetForcesInPerilAsync(context, _GAME_ID, _PLAYER_ID);
    }

    [Test, Description("A wholly wounded Force on a tile that will not feed it is in peril, because its next hunger kills it outright.")]
    public async Task ShouldReportAWhollyWoundedForceOnAHungryTile()
    {
        await AddForceAsync(7, healthyCount: 0, injuredCount: 1);

        Assert.That(await ReadAsync(), Is.EquivalentTo(new[] { 7 }));
    }

    [TestCase(TileSupportLevel.Insufficient, true, Description = "Part-fed still kills a Force with nobody healthy left.")]
    [TestCase(TileSupportLevel.Exhausted, true, Description = "A stripped tile kills a Force with nobody healthy left.")]
    [TestCase(TileSupportLevel.OneTurn, false, Description = "Food for this Turn means no hunger at its end.")]
    [TestCase(TileSupportLevel.Plenty, false, Description = "Plenty of food means no hunger at all.")]
    public async Task ShouldJudgePerilByTheTilesSupportLevel(TileSupportLevel level, bool expectedInPeril)
    {
        GivenSupport(level);
        await AddForceAsync(7, healthyCount: 0, injuredCount: 1);

        Assert.That((await ReadAsync()).Contains(7), Is.EqualTo(expectedInPeril));
    }

    [Test, Description("A hungry Force with anyone still healthy is not in peril, since a Turn's hunger wounds the healthy before it kills.")]
    public async Task ShouldNotReportAForceWithHealthyIndividuals()
    {
        await AddForceAsync(7, healthyCount: 1, injuredCount: 5);

        Assert.That(await ReadAsync(), Is.Empty);
    }

    [Test, Description("A wholly wounded Force on a tile that feeds it is not in peril.")]
    public async Task ShouldNotReportAForceOnAFedTile()
    {
        await AddForceAsync(7, healthyCount: 0, injuredCount: 1, tileId: _FED_TILE_ID);

        Assert.That(await ReadAsync(), Is.Empty);
    }

    [Test, Description("A Force in a Battle is fighting rather than foraging, so it does not starve and is not in peril.")]
    public async Task ShouldNotReportAForceInABattle()
    {
        await AddForceAsync(7, healthyCount: 0, injuredCount: 1, battleMapTileId: 900);

        Assert.That(await ReadAsync(), Is.Empty);
    }

    [Test, Description("Another Player's Force is never reported, whatever state it is in.")]
    public async Task ShouldNotReportAnotherPlayersForce()
    {
        await AddForceAsync(7, healthyCount: 0, injuredCount: 1, playerId: 2);

        Assert.That(await ReadAsync(), Is.Empty);
    }

    [Test, Description("A failed forecast reports no Force in peril rather than failing the whole possible-actions check.")]
    public async Task ShouldReportNothingWhenTheForecastFails()
    {
        _evaluator.EvaluateAsync(
                Arg.Any<AscendantEmpireContext>(),
                _GAME_ID,
                _PLAYER_ID,
                Arg.Any<IReadOnlyCollection<SightTerrain>>(),
                Arg.Any<CampaignMapGeometry>(),
                Arg.Any<IReadOnlyCollection<int>>(),
                Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyDictionary<int, TileSupport?>>.Fail("boom"));

        await AddForceAsync(7, healthyCount: 0, injuredCount: 1);

        Assert.That(await ReadAsync(), Is.Empty);
    }
}
