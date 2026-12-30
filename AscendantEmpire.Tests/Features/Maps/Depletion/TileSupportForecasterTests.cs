using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.Maps.Depletion;

/// <summary>
/// Tests for <see cref="TileSupportForecaster"/>: how many Turns a tile feeds a need with regrowth at the end of each Round, and the support level that earns.
/// </summary>
/// <remarks>
/// <para>
/// No database - the forecaster is pure. Which Forces make up the need, and reading the values, are covered in <c>TileSupportEvaluatorTests</c>.
/// </para>
/// <para>
/// Grassland has Forage 400 and Hunt 200: 600 food on land. At 25% it regrows 100 Forage and 50 Hunt a Round, 150 in all. Ocean has Fish 300 only. Both resources regrow in
/// the same 2:1 ratio they are eaten in, so the pool's total simply falls by <c>need − 150</c> a Round and the expected Turns can be read off by hand.
/// </para>
/// </remarks>
[TestFixture]
internal class TileSupportForecasterTests
{
    private static readonly PlayerYieldValues _VALUES = new(playerId: 1, new Dictionary<(BiomeType Biome, TileResource Resource), ScaledAmount?>
    {
        [(BiomeType.Grassland, TileResource.Forage)] = ScaledAmount.FromWhole(400),
        [(BiomeType.Grassland, TileResource.Hunt)] = ScaledAmount.FromWhole(200),
        [(BiomeType.Grassland, TileResource.Fish)] = null,
        [(BiomeType.Grassland, TileResource.RiverFish)] = ScaledAmount.FromWhole(15),
        [(BiomeType.Grassland, TileResource.Fodder)] = null,
        [(BiomeType.Ocean, TileResource.Forage)] = null,
        [(BiomeType.Ocean, TileResource.Hunt)] = null,
        [(BiomeType.Ocean, TileResource.Fish)] = ScaledAmount.FromWhole(300),
        [(BiomeType.Ocean, TileResource.Fodder)] = null
    });

    private const int _FORAGE_ASSET = 10;
    private const int _GAME_ASSET = 11;
    private const int _FISH_ASSET = 12;
    private const int _BERRIES_ASSET = 20;

    private static readonly Dictionary<SustenanceResource, int> _SUSTENANCE_ASSET_IDS = new()
    {
        [SustenanceResource.Forage] = _FORAGE_ASSET,
        [SustenanceResource.Hunt] = _GAME_ASSET,
        [SustenanceResource.Fish] = _FISH_ASSET
    };

    /// <summary>
    /// Every Asset the Forces can eat, each at 1.0 so the Turns below can still be read off by hand.
    /// </summary>
    private static readonly Dictionary<int, long> _AMOUNT_PER_UNIT = new()
    {
        [_FORAGE_ASSET] = 1_000,
        [_GAME_ASSET] = 1_000,
        [_FISH_ASSET] = 1_000,
        [_BERRIES_ASSET] = 1_000
    };

    [TestCase(200, 3, TileSupportLevel.Plenty, Description = "600 food feeds 200 for three whole Turns.")]
    [TestCase(300, 2, TileSupportLevel.Plenty, Description = "Exactly two Turns of food is plenty: the boundary is inclusive.")]
    [TestCase(300.001, 1, TileSupportLevel.OneTurn, Description = "A thousandth over half the pool is only one Turn.")]
    [TestCase(600, 1, TileSupportLevel.OneTurn, Description = "Exactly one Turn of food is one Turn: the boundary is inclusive.")]
    [TestCase(600.001, 0, TileSupportLevel.Insufficient, Description = "A thousandth short of one Turn cannot feed the whole Force.")]
    public void ShouldMatchPlainDivisionWhenTheBiomeHasNoRegenerationPercent(decimal need, int expectedTurns, TileSupportLevel expectedLevel)
    {
        TileSupport? support = ForecastGrassland(ScaledAmount.FromDecimal(need), regenerationPercent: null);

        Assert.That(support, Is.EqualTo(new TileSupport(expectedLevel, expectedTurns)));
    }

    [Test, Description("A riverbank supports Forces the dry ground beside it cannot: 480 Forage, 240 Hunt and 30 Fish is 750, two Turns of 335 where 600 is only one.")]
    public void ShouldSupportMoreTurnsOnARiverbank()
    {
        ScaledAmount need = ScaledAmount.FromWhole(335);
        var rivers = new TileRivers { South = RiverWidth.Large };

        TileSupport? dry = ForecastGrassland(need, regenerationPercent: null);
        TileSupport? riverbank = ForecastGrassland(need, regenerationPercent: null, rivers);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(dry, Is.EqualTo(new TileSupport(TileSupportLevel.OneTurn, 1)));
            Assert.That(riverbank, Is.EqualTo(new TileSupport(TileSupportLevel.Plenty, 2)));
        }
    }

    [Test, Description("With no regeneration values found at all, the tile does not regrow and the forecast is plain division rather than a failure.")]
    public void ShouldNotRegrowWithoutRegenerationValues()
    {
        TileSupport? support = Forecast(ScaledAmount.FromWhole(250), isWater: false, BiomeType.Grassland, depletion: null, regeneration: null);

        Assert.That(support, Is.EqualTo(new TileSupport(TileSupportLevel.Plenty, 2)));
    }

    [Test, Description("Regrowth adds Turns: 250 a Turn against 150 regrown a Round leaves 600, 500, 400, 300 - four Turns where plain division gives two.")]
    public void ShouldCountTheTurnsRegrowthAdds()
    {
        TileSupport? support = ForecastGrassland(ScaledAmount.FromWhole(250), regenerationPercent: 0.25m);

        Assert.That(support, Is.EqualTo(new TileSupport(TileSupportLevel.Plenty, 4)));
    }

    [Test, Description("A need no larger than the regrowth is fed forever, so the tile lasts beyond the forecast and reports no count of Turns.")]
    public void ShouldLastBeyondTheForecastWhenRegrowthCoversTheNeed()
    {
        TileSupport? support = ForecastGrassland(ScaledAmount.FromWhole(150), regenerationPercent: 0.25m);

        Assert.That(support, Is.EqualTo(new TileSupport(TileSupportLevel.Plenty, null)));
    }

    [TestCase(false, Description = "A need that goes short on the Turn after the last one shown reports exactly that last Turn.")]
    [TestCase(true, Description = "A need still met on the Turn after the last one shown lasts beyond the forecast.")]
    public void ShouldStopTheForecastAfterTheLastTurnShown(bool lastsBeyondTheForecast)
    {
        // The pool of 600 regrows 150 a Turn, so a Turn's deficit d leaves 600 - (t - 1)d for Turn t, which feeds a need of 150 + d while (t - 1)d <= 450.
        const int pool = 600;
        const int regrowth = 150;
        int turnsShown = TileSupportForecaster.MAX_FORECAST_TURNS;
        int deficit = (pool - regrowth) / (lastsBeyondTheForecast ? turnsShown + 1 : turnsShown);

        TileSupport? support = ForecastGrassland(ScaledAmount.FromWhole(regrowth + deficit), regenerationPercent: 0.25m);

        Assert.That(support, Is.EqualTo(new TileSupport(TileSupportLevel.Plenty, lastsBeyondTheForecast ? null : turnsShown)));
    }

    [Test, Description("Forage taken above the Player's value is paid off by regrowth before any shows, so only the Hunt feeds: one Turn, where a tile at the Player's value would give more.")]
    public void ShouldPayOffTakenAboveThePlayersValueBeforeFoodShows()
    {
        // A stronger Player ate 500 Forage, 100 past this Player's 400. Regrowing 100 a Round only brings it back to 400: still nothing this Player can reach.
        var depletion = new CampaignMapDepletion { ForageTaken = ScaledAmount.FromWhole(500).RawValue };

        TileSupport? support = Forecast(ScaledAmount.FromWhole(150), isWater: false, BiomeType.Grassland, depletion, GrasslandRegeneration(0.25m));

        Assert.That(support, Is.EqualTo(new TileSupport(TileSupportLevel.OneTurn, 1)));
    }

    [Test, Description("A water tile feeds from Fish alone and regrows it: 120 a Turn against 30 a Round leaves 300, 210, 120 - three Turns where plain division gives two.")]
    public void ShouldForecastAWaterTileFromFish()
    {
        var oceanRegeneration = new BiomeRegenerationValues
        {
            BiomeType = BiomeType.Ocean,
            RegenerationPercent = 0.1m,
            BaseFishValue = ScaledAmount.FromWhole(300).RawValue
        };

        TileSupport? support = Forecast(ScaledAmount.FromWhole(120), isWater: true, BiomeType.Ocean, depletion: null, oceanRegeneration);

        Assert.That(support, Is.EqualTo(new TileSupport(TileSupportLevel.Plenty, 3)));
    }

    [TestCase(100, Description = "A tile with nothing left is exhausted for Forces standing on it, even though it will regrow: they starve this Turn.")]
    [TestCase(0, Description = "A tile with nothing left is exhausted even with nobody on it, so a stripped tile always reads as stripped.")]
    public void ShouldBeExhaustedWhenNothingIsAvailable(int need)
    {
        var depletion = new CampaignMapDepletion { ForageTaken = ScaledAmount.FromWhole(400).RawValue, HuntTaken = ScaledAmount.FromWhole(200).RawValue };

        TileSupport? support = Forecast(ScaledAmount.FromWhole(need), isWater: false, BiomeType.Grassland, depletion, GrasslandRegeneration(0.25m));

        Assert.That(support, Is.EqualTo(new TileSupport(TileSupportLevel.Exhausted, 0)));
    }

    [TestCase(800, 400, TileSupportLevel.Plenty, 2, Description = "A bank stock of 800 feeds 400 for two Turns.")]
    [TestCase(500, 400, TileSupportLevel.OneTurn, 1, Description = "A stock of 500 feeds 400 for one Turn only.")]
    [TestCase(300, 400, TileSupportLevel.Insufficient, 0, Description = "A stock short of one Turn cannot feed the whole Force.")]
    [TestCase(0, 400, TileSupportLevel.Exhausted, 0, Description = "Empty banks read as exhausted.")]
    [TestCase(10_000, 400, TileSupportLevel.Plenty, null, Description = "A stock beyond the forecast reports no count of Turns.")]
    public void ShouldForecastFromABankStockAsPlainDivision(int stock, int need, TileSupportLevel expectedLevel, int? expectedTurns)
    {
        TileSupport? support = TileSupportForecaster.ForecastFromStock(ScaledAmount.FromWhole(need), ScaledAmount.FromWhole(stock));

        Assert.That(support, Is.EqualTo(new TileSupport(expectedLevel, expectedTurns)));
    }

    [TestCase(0, 600, 400, TileSupportLevel.Plenty, null, Description = "A tile that covers the whole need every Turn lasts beyond the forecast, even with empty banks.")]
    [TestCase(300, 100, 400, TileSupportLevel.OneTurn, 1, Description = "The tile covers 100 a Turn, so the banks pay 300 a Turn and last one Turn.")]
    [TestCase(0, 100, 400, TileSupportLevel.Insufficient, 0, Description = "The tile alone falls short and the banks are empty, so not one whole Turn.")]
    public void ShouldCountTheTileAsAFallbackAfterTheBanks(int stock, int tilePerTurn, int need, TileSupportLevel expectedLevel, int? expectedTurns)
    {
        TileSupport? support = TileSupportForecaster.ForecastFromStock(ScaledAmount.FromWhole(need), ScaledAmount.FromWhole(stock), ScaledAmount.FromWhole(tilePerTurn));

        Assert.That(support, Is.EqualTo(new TileSupport(expectedLevel, expectedTurns)));
    }

    [Test, Description("A bank stock with nobody to feed says nothing, as a tile with food and no Forces does.")]
    public void ShouldReturnNullFromABankStockWhenThereIsNoNeed()
    {
        Assert.That(TileSupportForecaster.ForecastFromStock(ScaledAmount.Zero, ScaledAmount.FromWhole(100)), Is.Null);
    }

    [Test, Description("A berry patch adds Turns and then runs out, a patch being a stock that nothing grows back.")]
    public void ShouldCountMapResourceStockInTheForecast()
    {
        // 600 off the biome and 400 in the patch, eaten 250 a Turn with nothing regrowing: four Turns, where the biome alone gives two.
        TileSupport? support = Forecast(
            ScaledAmount.FromWhole(250),
            isWater: false,
            BiomeType.Grassland,
            depletion: null,
            regeneration: null,
            stocks: [Patch(instanceId: 5, available: 400)]);

        Assert.That(support, Is.EqualTo(new TileSupport(TileSupportLevel.Plenty, 4)));
    }

    [Test, Description("A stripped biome with a full patch on it is not Exhausted, the Forces standing on it eating perfectly well.")]
    public void ShouldNotReportExhaustedWhenOnlyAMapResourceRemains()
    {
        var depletion = new CampaignMapDepletion { ForageTaken = ScaledAmount.FromWhole(400).RawValue, HuntTaken = ScaledAmount.FromWhole(200).RawValue };

        TileSupport? support = Forecast(
            ScaledAmount.FromWhole(100),
            isWater: false,
            BiomeType.Grassland,
            depletion,
            regeneration: null,
            stocks: [Patch(instanceId: 5, available: 400)]);

        Assert.That(support, Is.EqualTo(new TileSupport(TileSupportLevel.Plenty, 4)));
    }

    [Test, Description("The forecast eats copies of the patches, so the caller's stock is left exactly as it was.")]
    public void ShouldNotChangeTheCallersMapResourceStock()
    {
        TileMapResourceStock patch = Patch(instanceId: 5, available: 400);

        Forecast(ScaledAmount.FromWhole(250), isWater: false, BiomeType.Grassland, depletion: null, regeneration: null, stocks: [patch]);

        Assert.That(patch.Available, Is.EqualTo(ScaledAmount.FromWhole(400)));
    }

    [Test, Description("A tile with food but nobody to feed has no support, so nothing is coloured.")]
    public void ShouldReturnNullWhenThereIsNoNeedAndFoodIsAvailable()
    {
        TileSupport? support = ForecastGrassland(ScaledAmount.Zero, regenerationPercent: 0.25m);

        Assert.That(support, Is.Null);
    }

    [Test, Description("The forecast plays out on a copy, so the caller's depletion row - possibly tracked - is left exactly as it was.")]
    public void ShouldNotChangeTheCallersDepletionRow()
    {
        var depletion = new CampaignMapDepletion { CampaignMapId = 7, GameId = 1, ForageTaken = 1_000, HuntTaken = 2_000, FedOnRound = 3 };

        Forecast(ScaledAmount.FromWhole(250), isWater: false, BiomeType.Grassland, depletion, GrasslandRegeneration(0.25m));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(depletion.ForageTaken, Is.EqualTo(1_000));
            Assert.That(depletion.HuntTaken, Is.EqualTo(2_000));
            Assert.That(depletion.FishTaken, Is.Zero);
            Assert.That(depletion.FodderTaken, Is.Zero);
            Assert.That(depletion.FedOnRound, Is.EqualTo(3));
        }
    }

    [Test, Description("A negative need is a defect in the caller and is refused rather than forecast.")]
    public void ShouldThrowForANegativeNeed()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ForecastGrassland(ScaledAmount.FromWhole(-1), regenerationPercent: 0.25m));
    }

    /// <summary>Forecasts an untouched Grassland tile at the given Regeneration Percent.</summary>
    private static TileSupport? ForecastGrassland(ScaledAmount need, decimal? regenerationPercent, TileRivers? rivers = null)
    {
        return Forecast(need, isWater: false, BiomeType.Grassland, depletion: null, GrasslandRegeneration(regenerationPercent), rivers: rivers);
    }

    /// <summary>
    /// Forecasts against the fixture's Assets and prices, which cost 1.0 each so a ration and an amount of food are the same number.
    /// </summary>
    private static TileSupport? Forecast(
        ScaledAmount need,
        bool isWater,
        BiomeType biome,
        CampaignMapDepletion? depletion,
        BiomeRegenerationValues? regeneration,
        IReadOnlyCollection<TileMapResourceStock>? stocks = null,
        TileRivers? rivers = null)
    {
        return TileSupportForecaster.Forecast(
            need,
            isWater,
            _VALUES,
            biome,
            depletion,
            regeneration,
            _SUSTENANCE_ASSET_IDS,
            _AMOUNT_PER_UNIT,
            stocks ?? [],
            rivers);
    }

    /// <summary>A berry patch on the tile, holding the given amount of its Asset.</summary>
    private static TileMapResourceStock Patch(int instanceId, long available)
    {
        return new TileMapResourceStock(instanceId, _BERRIES_ASSET, ScaledAmount.FromWhole(available), IsYieldEnabled: true);
    }

    /// <summary>Grassland's regeneration values: the same bases as the Player's values, at the given Percent.</summary>
    private static BiomeRegenerationValues GrasslandRegeneration(decimal? regenerationPercent)
    {
        return new BiomeRegenerationValues
        {
            BiomeType = BiomeType.Grassland,
            RegenerationPercent = regenerationPercent,
            BaseForageValue = ScaledAmount.FromWhole(400).RawValue,
            BaseHuntValue = ScaledAmount.FromWhole(200).RawValue,
            BaseRiverFishValue = ScaledAmount.FromWhole(15).RawValue
        };
    }
}
