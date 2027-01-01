using AscendantEmpire.Application.Features.Maps.MapResources.Classes;

namespace AscendantEmpire.Tests.Features.Maps.MapResources;

/// <summary>
/// Tests for <see cref="MapResourceDiscoveryRules"/>: how hard a tile is searched, the draw against it, and which layer is found next.
/// </summary>
[TestFixture]
internal sealed class MapResourceDiscoveryRulesTests
{
    private const long _GAME_SEED = 20270101;
    private const int _PLAYER_ID = 2;
    private const int _INSTANCES = 200;
    private const long _ORDINARY_DETECTION = 1_000;

    #region The roll
    [Test, Description("Splitting a Force changes nothing, because its troops are pooled before the square root.")]
    public void ShouldCountTheSameRollsWhenAForceIsSplit([Values(0, 1, 3)] int distance)
    {
        double whole = MapResourceDiscoveryRules.CountRolls([Unit(400, distance)], workingSettlements: 0);
        double split = MapResourceDiscoveryRules.CountRolls([.. Enumerable.Repeat(Unit(100, distance), 4)], workingSettlements: 0);

        Assert.That(split, Is.EqualTo(whole).Within(1e-9));
    }

    [Test, Description("A hundred ordinary troops, a Structure and a Settlement working the tile are each one full roll, and they add up.")]
    public void ShouldAddOneRollForEachKindOfSearcher()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(MapResourceDiscoveryRules.CountRolls([Unit(100, distance: 0)], workingSettlements: 0), Is.EqualTo(1).Within(1e-9));
            Assert.That(MapResourceDiscoveryRules.CountRolls([Structure()], workingSettlements: 0), Is.EqualTo(1).Within(1e-9));
            Assert.That(MapResourceDiscoveryRules.CountRolls([], workingSettlements: 1), Is.EqualTo(1).Within(1e-9));
            Assert.That(MapResourceDiscoveryRules.CountRolls([Unit(100, distance: 0), Structure()], workingSettlements: 1), Is.EqualTo(3).Within(1e-9));
        }
    }

    [Test, Description("Searching from further away is always worse, but never worthless.")]
    public void ShouldSearchLessWellWhenFurtherAway()
    {
        double[] factors = [.. Enumerable.Range(0, 6).Select(MapResourceDiscoveryRules.DistanceFactor)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(factors, Is.Ordered.Descending);
            Assert.That(factors, Is.Unique);
            Assert.That(factors, Is.All.GreaterThan(0));
        }
    }

    [Test, Description("The sharpest eyes count only while somebody healthy is behind them.")]
    public void ShouldIgnoreTheDetectionOfAUnitWithNoHealthyTroops()
    {
        var woundedScout = new DiscoveryWatcher(HealthyTroops: 0, Detection: 10 * _ORDINARY_DETECTION, Distance: 0);

        double without = MapResourceDiscoveryRules.CountRolls([Unit(100, distance: 0)], workingSettlements: 0);
        double with = MapResourceDiscoveryRules.CountRolls([Unit(100, distance: 0), woundedScout], workingSettlements: 0);

        Assert.That(with, Is.EqualTo(without).Within(1e-9));
    }

    [TestCase(1.0, 0.1, 1.0, Description = "A certain find succeeds however weak the search.")]
    [TestCase(1.0, 0.0, 0.0, Description = "Nobody searching finds nothing, even when a find would be certain.")]
    [TestCase(0.0, 5.0, 0.0, Description = "A Likelihood of 0 is never found.")]
    [TestCase(0.5, 2.0, 0.75, Description = "Each further roll is another independent chance.")]
    public void ShouldTurnRollsIntoAChance(double likelihood, double rolls, double expected)
    {
        Assert.That(MapResourceDiscoveryRules.ChanceOfDiscovery(likelihood, rolls), Is.EqualTo(expected).Within(1e-9));
    }

    [TestCase(0.1, 50, 500, 0.2, Description = "The percentage points and the share of the base are both added.")]
    [TestCase(0.9, 500, 0, 1.0, Description = "Never above certain.")]
    [TestCase(0.1, -500, 0, 0.0, Description = "Never below impossible.")]
    public void ShouldModifyTheLikelihood(decimal likelihood, long flatValue, long percentValue, double expected)
    {
        Assert.That(MapResourceDiscoveryRules.ModifyLikelihood(likelihood, flatValue, percentValue), Is.EqualTo(expected).Within(1e-9));
    }

    [Test, Description("A better search in the same Round tests the same draw, so stepping back and forth cannot re-roll, and a new Round draws again.")]
    public void ShouldDrawOncePerRound()
    {
        int[] found = FoundOn(roundNumber: 1, rolls: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(found, Is.Not.Empty);
            Assert.That(found, Is.SubsetOf(FoundOn(roundNumber: 1, rolls: 2)));
            Assert.That(FoundOn(roundNumber: 2, rolls: 1), Is.Not.EquivalentTo(found));
        }
    }
    #endregion

    #region Layers
    /// <remarks>Each layer from the top: <c>x</c> has contents, <c>-</c> is empty, <c>L</c> has contents and is locked. A result of 0 stands for none.</remarks>
    [TestCase("xx", 0, 1, 1, Description = "A new deposit is found through its surface.")]
    [TestCase("-x", 0, 2, 1, Description = "Observers skip an empty layer, which a search reports.")]
    [TestCase("-L", 0, 0, 1, Description = "A locked layer stops Observers.")]
    [TestCase("xx", 1, 0, 2, Description = "Below a known layer with contents, only a search finds more.")]
    [TestCase("-x", 1, 2, 2, Description = "A deposit whose known layers are worked out is open to Observers again.")]
    [TestCase("-L", 1, 0, 0, Description = "A locked layer stops a search as well.")]
    [TestCase("--", 0, 0, 1, Description = "There is nothing for Observers to find in an empty deposit.")]
    [TestCase("xx", 2, 0, 0, Description = "There is nothing below the last layer.")]
    public void ShouldChooseTheNextLayer(string layers, int deepestSurveyed, int expectedObserved, int expectedSearched)
    {
        DiscoverableLayer[] built = [.. layers.Select((layer, index) => new DiscoverableLayer(index + 1, HasContents: layer != '-', IsLocked: layer == 'L'))];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(MapResourceDiscoveryRules.LayerToObserve(built, deepestSurveyed) ?? 0, Is.EqualTo(expectedObserved));
            Assert.That(MapResourceDiscoveryRules.LayerToSearch(built, deepestSurveyed) ?? 0, Is.EqualTo(expectedSearched));
        }
    }
    #endregion

    private static int[] FoundOn(int roundNumber, double rolls)
    {
        return [.. Enumerable.Range(1, _INSTANCES).Where(id => MapResourceDiscoveryRules.IsDiscovered(_GAME_SEED, id, _PLAYER_ID, roundNumber, layerNumber: 0, likelihood: 0.5, rolls))];
    }

    private static DiscoveryWatcher Unit(int healthyTroops, int distance)
    {
        return new DiscoveryWatcher(healthyTroops, _ORDINARY_DETECTION, distance);
    }

    private static DiscoveryWatcher Structure()
    {
        return new DiscoveryWatcher(HealthyTroops: null, _ORDINARY_DETECTION, Distance: 0);
    }
}
