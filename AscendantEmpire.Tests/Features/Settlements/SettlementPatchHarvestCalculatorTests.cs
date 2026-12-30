using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.MapResources;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="SettlementPatchHarvestCalculator"/>: how much of a MapResource patch a Settlement takes in a Round, and how a Distribution's take splits
/// into its Assets.
/// </summary>
/// <remarks>
/// No database - the calculator is pure. The patch is the design's berry patch: 1,000 when first worked and 10% growth, on a tile needing 40 workers.
/// </remarks>
[TestFixture]
internal class SettlementPatchHarvestCalculatorTests
{
    private const long _FIRST_WORKED = 1_000_000;
    private const decimal _GROWTH = 0.10m;
    private const int _REQUIREMENT = 40;

    private static readonly ScaledPercent _STRIP_RATE = ScaledPercent.FromWholePercent(20);

    [TestCase(300_000L, Description = "The smallest Grassland berry patch.")]
    [TestCase(2_000_000L, Description = "The largest Grassland berry patch.")]
    public void ShouldEmptyAPatchInFiveRoundsWhateverItsSize(long firstWorkedRaw)
    {
        long quantity = firstWorkedRaw;
        int rounds = 0;

        while (quantity > 0 && rounds < 50)
        {
            quantity -= SettlementPatchHarvestCalculator.CalculateTakeRaw(quantity, firstWorkedRaw, 0.15m, _STRIP_RATE, _REQUIREMENT, _REQUIREMENT, PatchTakeMode.Strip);
            quantity = quantity == 0 ? 0 : MapResourceRegenerationRules.Grow(quantity, maximumQuantity: 5_000_000, 0.15m);
            rounds++;
        }

        Assert.That(rounds, Is.EqualTo(5));
    }

    [Test, Description("Pins that a forest felled by a full crew every Round empties completely, whatever its size, growth or mix of woods, since only an empty patch goes dormant.")]
    public void ShouldEmptyAFelledForestWhateverItsMix(
        [Values(3_000_000L, 9_000_000L, 16_000_000L)] long firstWorkedRaw,
        [Values(0.02, 0.03, 0.04)] double growth,
        [Values("100", "85,13,2", "70,12,9,8,1")] string woodPercentages)
    {
        const int MAX_ROUNDS = 300;
        ScaledPercent fellRate = ExtractionRateCalculator.BASE_STRIP_RATES[ExtractionMethod.Fell];
        IReadOnlyCollection<DistributedQuantity> woods =
            [.. woodPercentages.Split(',').Select((percentage, index) => new DistributedQuantity { AssetId = index + 1, Amount = firstWorkedRaw * int.Parse(percentage) / 100 })];

        for (int round = 0; round < MAX_ROUNDS && woods.Sum(wood => wood.Amount) > 0; round++)
        {
            long take = SettlementPatchHarvestCalculator.CalculateTakeRaw(
                woods.Sum(wood => wood.Amount), firstWorkedRaw, (decimal)growth, fellRate, _REQUIREMENT, _REQUIREMENT, PatchTakeMode.Strip);
            IReadOnlyDictionary<int, long> felled = SettlementPatchHarvestCalculator.SplitDistributionTake(woods, take);

            woods = [.. woods.Select(wood => wood with { Amount = wood.Amount - felled.GetValueOrDefault(wood.AssetId) })];
            woods = MapResourceRegenerationRules.GrowDistribution(woods, maximumQuantity: 26_000_000, (decimal)growth);
        }

        Assert.That(woods.Sum(wood => wood.Amount), Is.Zero, $"Left standing after {MAX_ROUNDS} Rounds: {string.Join(", ", woods.Select(wood => wood.Amount))}");
    }

    [Test, Description("Pins that a fully staffed patch in strip mode gives its regrowth plus the strip rate's share of what it held when first worked: 100 + 200.")]
    public void ShouldTakeTheRegrowthPlusTheStripShareOfTheFirstWorkedQuantityWhenStripping()
    {
        long take = SettlementPatchHarvestCalculator.CalculateTakeRaw(_FIRST_WORKED, _FIRST_WORKED, _GROWTH, _STRIP_RATE, _REQUIREMENT, _REQUIREMENT, PatchTakeMode.Strip);

        Assert.That(take, Is.EqualTo(300_000));
    }

    [Test, Description("Pins that the take is capped at what the patch holds, so the last 94 of a stripped patch are taken rather than the 209 asked for.")]
    public void ShouldCapTheTakeAtWhatThePatchHoldsWhenTheStripAsksForMore()
    {
        long take = SettlementPatchHarvestCalculator.CalculateTakeRaw(94_000, _FIRST_WORKED, _GROWTH, _STRIP_RATE, _REQUIREMENT, _REQUIREMENT, PatchTakeMode.Strip);

        Assert.That(take, Is.EqualTo(94_000));
    }

    [Test, Description("Pins that a half-staffed tile takes half of what a fully staffed one would, since one crew works the tile and its patches together.")]
    public void ShouldTakeTheStaffedShareWhenTheTileIsPartlyStaffed()
    {
        long take = SettlementPatchHarvestCalculator.CalculateTakeRaw(_FIRST_WORKED, _FIRST_WORKED, _GROWTH, _STRIP_RATE, 20, _REQUIREMENT, PatchTakeMode.Strip);

        Assert.That(take, Is.EqualTo(150_000));
    }

    [Test, Description("Pins that sustainable mode takes only the regrowth, ignoring the strip rate, so a managed patch holds steady.")]
    public void ShouldTakeOnlyTheRegrowthWhenSustainable()
    {
        long take = SettlementPatchHarvestCalculator.CalculateTakeRaw(_FIRST_WORKED, _FIRST_WORKED, _GROWTH, _STRIP_RATE, _REQUIREMENT, _REQUIREMENT, PatchTakeMode.Sustainable);

        Assert.That(take, Is.EqualTo(100_000));
    }

    [Test, Description("Pins that the regrowth of a small patch is the minimum growth, the same floor regeneration grows it by.")]
    public void ShouldCountTheMinimumGrowthAsTheRegrowthOfASmallPatch()
    {
        long take = SettlementPatchHarvestCalculator.CalculateTakeRaw(5_000, _FIRST_WORKED, _GROWTH, ScaledPercent.Zero, _REQUIREMENT, _REQUIREMENT, PatchTakeMode.Sustainable);

        Assert.That(take, Is.EqualTo(1_000));
    }

    [Test, Description("Pins that a tile with no workers takes nothing from its patches.")]
    public void ShouldTakeNothingWhenTheTileHasNoWorkers()
    {
        long take = SettlementPatchHarvestCalculator.CalculateTakeRaw(_FIRST_WORKED, _FIRST_WORKED, _GROWTH, _STRIP_RATE, 0, _REQUIREMENT, PatchTakeMode.Strip);

        Assert.That(take, Is.EqualTo(0));
    }

    [Test, Description("Pins that an exhausted patch gives nothing, rather than its minimum growth.")]
    public void ShouldTakeNothingWhenThePatchIsEmpty()
    {
        long take = SettlementPatchHarvestCalculator.CalculateTakeRaw(0, _FIRST_WORKED, _GROWTH, _STRIP_RATE, _REQUIREMENT, _REQUIREMENT, PatchTakeMode.Strip);

        Assert.That(take, Is.EqualTo(0));
    }

    [Test, Description("Pins the design's Distribution example: 200 from oak 200, generic 10,000, cedar 30 gives oak 3 and generic 195, and cedar's share under one unit stays.")]
    public void ShouldFloorEachShareOfADistributionTakeToWholeUnits()
    {
        IReadOnlyDictionary<int, long> split = SettlementPatchHarvestCalculator.SplitDistributionTake(
            [new DistributedQuantity { AssetId = 1, Amount = 200_000 }, new DistributedQuantity { AssetId = 2, Amount = 10_000_000 }, new DistributedQuantity { AssetId = 3, Amount = 30_000 }],
            200_000);

        Assert.That(split, Is.EquivalentTo(new Dictionary<int, long> { [1] = 3_000, [2] = 195_000 }));
    }

    [Test, Description("Pins that a take larger than the Distribution holds takes everything and no more.")]
    public void ShouldTakeTheWholeDistributionWhenTheTakeExceedsIt()
    {
        IReadOnlyDictionary<int, long> split = SettlementPatchHarvestCalculator.SplitDistributionTake([new DistributedQuantity { AssetId = 1, Amount = 2_000 }], 9_000);

        Assert.That(split, Is.EquivalentTo(new Dictionary<int, long> { [1] = 2_000 }));
    }
}
