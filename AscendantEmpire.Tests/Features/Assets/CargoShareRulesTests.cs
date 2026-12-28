using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;

namespace AscendantEmpire.Tests.Features.Assets;

/// <summary>
/// Unit tests for <see cref="CargoShareRules"/>. Every quantity and weight is raw, so 1,000 is one.
/// </summary>
internal class CargoShareRulesTests
{
    private const int _GRAIN = 1;
    private const int _IRON = 2;
    private const long _CAPACITY_PER_TROOP = 3_000;

    [Test, Description("Each new Unit takes cargo in proportion to its healthy troops, since only they carry.")]
    public void ShouldShareCargoByHealthyTroops()
    {
        List<List<CargoCredit>> shares = Share([Grain(30_000)], healthyBeforeSplit: 100, 25, 25);

        Assert.That(shares.Select(credits => credits.Single()), Is.All.EqualTo(new CargoCredit(_GRAIN, 7_500)));
    }

    [Test, Description("Shares round down, so whatever does not divide stays with the original Unit.")]
    public void ShouldRoundSharesDown()
    {
        List<List<CargoCredit>> shares = Share([Grain(100)], healthyBeforeSplit: 30, 10, 10);

        Assert.That(shares.Select(credits => credits.Single().RawQuantity), Is.EqualTo(new[] { 33, 33 }));
    }

    [Test, Description("A Unit of nothing but wounded can carry nothing, so it takes nothing.")]
    public void ShouldGiveNothingToAUnitWithNoHealthyTroops()
    {
        List<List<CargoCredit>> shares = Share([Grain(30_000)], healthyBeforeSplit: 100, 0, 25);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(shares[0], Is.Empty);
            Assert.That(shares[1], Is.Not.Empty);
        }
    }

    [Test, Description("With no healthy troops anywhere there is nobody to share the cargo between.")]
    public void ShouldShareNothingWhenNobodyIsHealthy()
    {
        Assert.That(Share([Grain(30_000)], healthyBeforeSplit: 0, 0), Is.EqualTo(new[] { Array.Empty<CargoCredit>() }));
    }

    [Test, Description("When the original was over its capacity, a new Unit takes only what it can carry.")]
    public void ShouldLimitAShareToWhatTheNewUnitCanCarry()
    {
        List<List<CargoCredit>> shares = Share([Grain(200_000)], healthyBeforeSplit: 40, 10);

        Assert.That(shares.Single().Single().RawQuantity, Is.EqualTo(30_000));
    }

    [Test, Description("Rounding across several Assets must not put a new Unit over its capacity, because the credit would be refused whole.")]
    public void ShouldKeepTheWeightOfSeveralAssetsWithinCapacity()
    {
        List<List<CargoCredit>> shares = Share([Grain(100_001), new CarriedAsset(_IRON, 70_003, 2_500)], healthyBeforeSplit: 40, 7);

        long weight = shares.Single().Sum(credit => ForceCarryingCapacityCalculator.CalculateWeightRaw(credit.RawQuantity, credit.AssetId == _IRON ? 2_500 : 1_000));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(shares.Single(), Has.Count.EqualTo(2));
            Assert.That(weight, Is.InRange(20_990, 7 * _CAPACITY_PER_TROOP));
        }
    }

    [Test, Description("An Asset with no Carrying Weight cannot be credited to a Unit, so it stays where it is.")]
    public void ShouldLeaveAnAssetThatCannotBeCarried()
    {
        List<List<CargoCredit>> shares = Share([new CarriedAsset(_IRON, 10_000, null), Grain(10_000)], healthyBeforeSplit: 100, 50);

        Assert.That(shares.Single(), Is.EqualTo(new[] { new CargoCredit(_GRAIN, 5_000) }));
    }

    private static CarriedAsset Grain(long quantityRaw)
    {
        return new CarriedAsset(_GRAIN, quantityRaw, CarryingWeightRaw: 1_000);
    }

    private static List<List<CargoCredit>> Share(IReadOnlyCollection<CarriedAsset> cargo, int healthyBeforeSplit, params int[] newUnitHealthyCounts)
    {
        return CargoShareRules.Share(cargo, healthyBeforeSplit, newUnitHealthyCounts, _CAPACITY_PER_TROOP);
    }
}
