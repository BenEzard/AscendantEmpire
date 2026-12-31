using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for the bonus a Player's technologies add to a patch's harvest: which bonuses cover a patch, how the Round's share is rolled, and what it changes.
/// </summary>
/// <remarks>
/// No database - everything here is pure.
/// </remarks>
[TestFixture]
internal class PatchYieldBonusTests
{
    private const int _TYPE_ID = 5;
    private const int _OTHER_TYPE_ID = 6;
    private const int _MEAT_ASSET_ID = 1;
    private const int _FEATHERS_ASSET_ID = 2;
    private const int _REQUIREMENT = 40;

    private static readonly PlayerExtractionRates _RATES = PlayerExtractionRates.FromModifiers(playerId: 1, ExtractionRateCalculator.BASE_STRIP_RATES, []);

    [Test, Description("The share depends on the Game, Round, Player and MapResourceType and nothing else, so re-running a Round repeats it and no two of them move together.")]
    public void ShouldRollOneShareForEachGameRoundPlayerAndType()
    {
        decimal share = PatchYieldBonusRules.RollShare(gameSeed: 1, roundNumber: 2, playerId: 3, mapResourceTypeId: 4);

        decimal[] others =
        [
            PatchYieldBonusRules.RollShare(gameSeed: 9, roundNumber: 2, playerId: 3, mapResourceTypeId: 4),
            PatchYieldBonusRules.RollShare(gameSeed: 1, roundNumber: 9, playerId: 3, mapResourceTypeId: 4),
            PatchYieldBonusRules.RollShare(gameSeed: 1, roundNumber: 2, playerId: 9, mapResourceTypeId: 4),
            PatchYieldBonusRules.RollShare(gameSeed: 1, roundNumber: 2, playerId: 3, mapResourceTypeId: 9)
        ];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(PatchYieldBonusRules.RollShare(gameSeed: 1, roundNumber: 2, playerId: 3, mapResourceTypeId: 4), Is.EqualTo(share));
            Assert.That(others, Has.None.EqualTo(share));
        }
    }

    [Test, Description("Over many Rounds the shares spread evenly from none to all of the maximum, so the average auto-selection and the food simulator use is the real one.")]
    public void ShouldSpreadTheShareEvenlyOverManyRounds()
    {
        decimal[] shares = [.. Enumerable.Range(1, 2_000).Select(round => PatchYieldBonusRules.RollShare(gameSeed: 1, round, playerId: 3, _TYPE_ID))];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(shares, Is.All.InRange(0m, 1m));
            Assert.That(shares.Min(), Is.LessThan(0.05m));
            Assert.That(shares.Max(), Is.GreaterThan(0.95m));
            Assert.That(shares.Average(), Is.EqualTo(PatchYieldBonusRules.AVERAGE_SHARE).Within(0.03m));
        }
    }

    [Test, Description("Bonuses add up when they name the patch's type and its terrain or none, and a bonus to another type never reaches it.")]
    public void ShouldAddUpOnlyTheBonusesThatCoverThePatch(
        [Values(null, BiomeType.Forest, BiomeType.Desert)] BiomeType? biome,
        [Values(null, CampaignMapGeographyType.Hilly, CampaignMapGeographyType.Flat)] CampaignMapGeographyType? geography)
    {
        var bonuses = new PlayerPatchYieldBonuses(
        [
            new PatchYieldBonus(_TYPE_ID, Biome: null, Geography: null, MaximumBonus: 100),
            new PatchYieldBonus(_TYPE_ID, biome, geography, MaximumBonus: 30),
            new PatchYieldBonus(_OTHER_TYPE_ID, Biome: null, Geography: null, MaximumBonus: 500)
        ]);

        bool isCovered = biome is null or BiomeType.Forest && geography is null or CampaignMapGeographyType.Hilly;

        Assert.That(bonuses.GetMaximumBonus(_TYPE_ID, BiomeType.Forest, CampaignMapGeographyType.Hilly).RawValue, Is.EqualTo(isCovered ? 130 : 100));
    }

    [Test, Description("The bonus raises every Asset the patch gives by its share of the maximum, and never what the patch is charged, whatever the roll.")]
    public void ShouldRaiseEveryAssetButNotTheCharge([Values(0, 0.5, 1)] double share, [Values(0, 10, 250)] int maximumPercent)
    {
        SettlementPatchTake normal = Measure(BuildPatch(maximumPercent: 0), (decimal)share);
        SettlementPatchTake raised = Measure(BuildPatch(maximumPercent), (decimal)share);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(raised.ChargeRaw, Is.EqualTo(normal.ChargeRaw));

            foreach ((int assetId, long amountRaw) in normal.AssetsRawByAssetId)
            {
                Assert.That(raised.AssetsRawByAssetId[assetId], Is.EqualTo(amountRaw * (1 + ((decimal)share * maximumPercent / 100))).Within(1));
            }
        }
    }

    [Test, Description("A Distribution gets no bonus, since what it gives is the same units it is charged.")]
    public void ShouldLeaveADistributionAlone()
    {
        SettlementPatch patch = BuildPatch(maximumPercent: 50) with
        {
            ExtractionMethod = ExtractionMethod.Fell,
            IsDistribution = true,
            Amounts = [new DistributedQuantity { AssetId = _MEAT_ASSET_ID, Amount = 1_000_000 }]
        };

        SettlementPatchTake take = Measure(patch, bonusShare: 1);

        Assert.That(take.AssetsRawByAssetId.Values.Sum(), Is.EqualTo(take.ChargeRaw));
    }

    [Test, Description("Auto-selection scores a tile by the average bonus, so the workers go to the same tiles whatever the Round's roll is.")]
    public void ShouldScoreATileByTheAverageBonus()
    {
        SettlementPatch patch = BuildPatch(maximumPercent: 50);
        var values = new SettlementHarvestValues(
            PlayerYieldValues.FromModifiers(playerId: 1, new Dictionary<(BiomeType, TileResource), ScaledAmount?>(), []),
            PlayerLabourRequirements.FromModifiers(playerId: 1, new Dictionary<BiomeType, int> { [BiomeType.Forest] = _REQUIREMENT }, []),
            _RATES,
            SustenanceAssetIds: new Dictionary<SustenanceResource, int>(),
            MaterialAssetIds: new Dictionary<MaterialResource, int>(),
            RationCostByAssetId: new Dictionary<int, long>());

        SettlementTileHarvest harvest = SettlementTileHarvestCalculator.MeasureFullYield(BiomeType.Forest, isWater: false, rivers: null, [patch], values);

        Assert.That(harvest.Materials.RawValue, Is.EqualTo(Measure(patch, PatchYieldBonusRules.AVERAGE_SHARE).AssetsRawByAssetId.Values.Sum()));
    }

    private static SettlementPatchTake Measure(SettlementPatch patch, decimal bonusShare)
    {
        return SettlementTileHarvestCalculator.MeasurePatchTake(patch, _RATES, workers: _REQUIREMENT, requirement: _REQUIREMENT, bonusShare)!;
    }

    private static SettlementPatch BuildPatch(int maximumPercent)
    {
        return new SettlementPatch(
            MapResourceInstanceId: 1,
            _TYPE_ID,
            Slot: 1,
            ExtractionMethod.Hunt,
            IsDistribution: false,
            QuantityRaw: 1_000_000,
            Amounts: [],
            Yields: [new SettlementPatchYield(_MEAT_ASSET_ID, 4_000), new SettlementPatchYield(_FEATHERS_ASSET_ID, 300)],
            FirstWorkedQuantityRaw: 1_000_000,
            GrowthPercentage: 0.1m)
        {
            MaximumYieldBonus = ScaledPercent.FromWholePercent(maximumPercent)
        };
    }
}
