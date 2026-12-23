using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Domain.Enums.Maps;

using static AscendantEmpire.Application.MapGeneration.Landscape.LandscapeSubBiomes;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for the sub-biome rules and the patches they place, so the numbers can be tuned without breaking what holds them together.
/// </summary>
internal class LandscapeSubBiomesTests
{
    private const long _SEED = 424242;

    private static readonly CampaignMapGeometry _GEOMETRY = new(CampaignMapOffsetId: 1, Width: 6, Height: 6, WrapsHorizontally: false, WrapsVertically: false);

    private static IEnumerable<IGrouping<BiomeType, SubBiomeRule>> RulesByCampaignBiome()
    {
        return RULES.SelectMany(rule => rule.Under, (rule, biome) => (Biome: biome, Rule: rule)).GroupBy(entry => entry.Biome, entry => entry.Rule);
    }

    [Test, Description("The shares under any one campaign biome add up to no more than a quarter, the rough ceiling on how much ground sub-biomes take.")]
    public void SharesUnderEachBiomeStayWithinAQuarter()
    {
        foreach (IGrouping<BiomeType, SubBiomeRule> group in RulesByCampaignBiome())
        {
            Assert.That(group.Sum(rule => rule.Share), Is.AtMost(0.25 + 1e-9), group.Key.ToString());
        }
    }

    [Test, Description("A square picks at most one rule, so the chances under any one campaign biome must fit within a single draw.")]
    public void ChancesUnderEachBiomeFitInOneDraw()
    {
        foreach (IGrouping<BiomeType, SubBiomeRule> group in RulesByCampaignBiome())
        {
            Assert.That(group.Sum(GetChance), Is.AtMost(1), group.Key.ToString());
        }
    }

    [Test, Description("Every rule's patch fits within the reach the square search covers, and its altitude range is the right way round.")]
    public void RulesFitTheGrid()
    {
        Assert.That(REACH, Is.AtMost(SPACING));

        foreach (SubBiomeRule rule in RULES)
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(rule.Smallest, Is.InRange(1, rule.Largest), rule.Biome.ToString());
                Assert.That(rule.Largest, Is.LessThan(REACH), rule.Biome.ToString());
                Assert.That(rule.Lowest, Is.AtMost(rule.Highest), rule.Biome.ToString());
                Assert.That(rule.Share, Is.GreaterThan(0), rule.Biome.ToString());
                Assert.That(rule.Biome, Is.Not.EqualTo(BattleMapBiomeType.Ford), "Fords are placed on rivers, not scattered.");
            }
        }
    }

    [Test, Description("Every campaign biome's plain row has the same name, which is what lets a tile fall back to its plain biome.")]
    public void PlainRowsShareTheirCampaignBiomesNames()
    {
        foreach (BiomeType biome in Enum.GetValues<BiomeType>())
        {
            Assert.That(GetPlain(biome).ToString(), Is.EqualTo(biome.ToString()));
        }
    }

    [Test, Description("A site whose altitude, setting or water rules out every sub-biome keeps its plain row, wherever it lies.")]
    public void UnsuitableGroundStaysPlain()
    {
        SubBiomeSite highJungle = new(BiomeType.Jungle, Altitude: 4, IsRiver: false, NearSea: true, NearRiver: false);
        SubBiomeSite riverWater = new(BiomeType.Coastal, Altitude: -1, IsRiver: true, NearSea: false, NearRiver: true);

        foreach ((int x, int y) in Cells())
        {
            Assert.That(Choose(_SEED, x, y, 47, _GEOMETRY, highJungle), Is.EqualTo(BattleMapBiomeType.Jungle), "No jungle sub-biome grows at altitude 4.");
            Assert.That(Choose(_SEED, x, y, 47, _GEOMETRY, riverWater), Is.EqualTo(BattleMapBiomeType.Coastal), "Shallows and reefs are for the sea, not rivers.");
        }
    }

    [Test, Description("Mangrove only grows at the waterline beside the sea, and does grow there somewhere.")]
    public void MangroveKeepsToTheShore()
    {
        SubBiomeSite shore = new(BiomeType.Jungle, Altitude: 0, IsRiver: false, NearSea: true, NearRiver: false);
        SubBiomeSite inland = shore with { NearSea = false };

        Assert.That(Cells().Any(cell => Choose(_SEED, cell.X, cell.Y, 47, _GEOMETRY, shore) == BattleMapBiomeType.Mangrove), Is.True);
        Assert.That(Cells().Any(cell => Choose(_SEED, cell.X, cell.Y, 47, _GEOMETRY, inland) == BattleMapBiomeType.Mangrove), Is.False);
    }

    [Test, Description("Trees never stand on the cover that clears them, and still stand on cover that grows under them.")]
    public void TreelessCoverIsKnown()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(SuppressesTrees(BattleMapBiomeType.Clearing), Is.True);
            Assert.That(SuppressesTrees(BattleMapBiomeType.WaterBody), Is.True);
            Assert.That(SuppressesTrees(BattleMapBiomeType.Thicket), Is.False);
            Assert.That(SuppressesTrees(BattleMapBiomeType.Forest), Is.False);
        }
    }

    private static IEnumerable<(int X, int Y)> Cells()
    {
        return Enumerable.Range(0, 120 * 120).Select(index => (index % 120, index / 120));
    }
}
