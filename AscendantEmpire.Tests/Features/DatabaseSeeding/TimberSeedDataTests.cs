using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.DatabaseSeeding;

/// <summary>
/// Tests for Timber's scenario generator: that its generated scenarios come out as the archetype and band tables describe.
/// </summary>
/// <remarks>
/// <para>
/// No database. What every seeded MapResource has to satisfy, whatever kind it is, is in <see cref="MapResourceTypeSeedDataTests"/> — this fixture only
/// covers what is true of Timber alone.
/// </para>
/// <para>
/// Scenarios are generated rather than listed, so these are the only place the generated set is held to the intent behind it. They would catch a share table
/// that no longer sums to 100.
/// </para>
/// </remarks>
[TestFixture]
internal class TimberSeedDataTests
{
    /// <summary>
    /// The sizes a Forest or Woodland tile comes in. Kept apart from the jungle sizes because the two sets are offered to different Biomes, so filtering
    /// them together would credit a Biome with a size it is never offered.
    /// </summary>
    private static readonly int[] _BAMBOO_FREE_BAND_TOTALS = [3_000, 9_000, 16_000];

    /// <summary>
    /// The sizes a Jungle tile comes in.
    /// </summary>
    private static readonly int[] _JUNGLE_BAND_TOTALS = [6_000, 14_000, 24_000];

    /// <summary>
    /// Every size a tile can start at. Changing a band means changing one of these lists, which is the point: a scenario landing between them would mean the
    /// share arithmetic had drifted.
    /// </summary>
    private static readonly int[] _BAND_TOTALS = [.. _BAMBOO_FREE_BAND_TOTALS, .. _JUNGLE_BAND_TOTALS];

    private readonly TimberSeedData _timberSeed = new();

    private readonly Dictionary<string, int> _assetIdsByCode;

    private readonly AddOrUpdateMapResourceTypeDto _timber;

    public TimberSeedDataTests()
    {
        _assetIdsByCode = _timberSeed.AssetCodes
            .Select((code, index) => (Code: code, Id: index + 1))
            .ToDictionary(asset => asset.Code, asset => asset.Id);

        _timber = _timberSeed.Build(_assetIdsByCode);
    }

    [Test, Description("The step reports as many items as Timber generates scenarios, and each scenario has its own name so the editor's dropdown can tell them apart.")]
    public void ShouldReportEveryGeneratedScenarioUnderItsOwnName()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_timber.DistributionScenarios, Is.Not.Empty);
            Assert.That(_timberSeed.ItemCount, Is.EqualTo(_timber.DistributionScenarios.Count));
            Assert.That(_timber.DistributionScenarios.Select(scenario => scenario.DisplayName), Is.Unique, "Two scenarios would be indistinguishable in the editor's dropdown.");
        });
    }

    [Test, Description("A scenario's amounts sum to one of the quantity bands exactly, so the rounding of a share never loses or invents wood.")]
    public void ShouldMakeEveryScenarioSumToABandTotal()
    {
        Assert.Multiple(() =>
        {
            foreach (MapResourceDistributionScenarioDto scenario in _timber.DistributionScenarios)
            {
                int total = scenario.Amounts.Sum(amount => amount.Amount);

                Assert.That(_BAND_TOTALS, Does.Contain(total), $"Scenario {scenario.ScenarioNumber} ({scenario.DisplayName}) totals {total}, which is not a band total.");
            }
        });
    }

    [Test, Description("A rarer mix weighs less than a common one at the same size, so the rarity column really does decide how often a wood turns up.")]
    public void ShouldWeighARareMixBelowACommonOneAtTheSameSize()
    {
        int pureStand = WeightOf("Pure stand, established", BiomeType.Forest);
        int oakRich = WeightOf("Oak rich, established", BiomeType.Forest);
        int ebonyStand = WeightOf("Ebony stand, established", BiomeType.Forest);

        Assert.Multiple(() =>
        {
            Assert.That(pureStand, Is.GreaterThan(oakRich));
            Assert.That(oakRich, Is.GreaterThan(ebonyStand));
        });
    }

    /// <summary>
    /// One named scenario's weight in one Biome.
    /// </summary>
    private int WeightOf(string displayName, BiomeType biomeType)
    {
        MapResourceDistributionScenarioDto scenario = _timber.DistributionScenarios.Single(scenario => scenario.DisplayName == displayName);

        return scenario.BiomeWeights.Single(weight => weight.BiomeType == biomeType).Weight;
    }
}
