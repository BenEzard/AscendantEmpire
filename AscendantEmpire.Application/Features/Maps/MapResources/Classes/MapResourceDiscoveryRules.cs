using AscendantEmpire.Application.Helpers.Randomness;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Classes;

/// <summary>
/// One of a Player's own Observers with a deposit's tile in Sight, reduced to what it adds to the search.
/// </summary>
/// <param name="HealthyTroops">Null for a Structure only: a Unit whose count is not known is passed as 0.</param>
/// <param name="Detection">Fixed-point at Scale 1,000.</param>
/// <param name="Distance">Tiles between the Observer and the deposit, Chebyshev and wrap-aware.</param>
internal sealed record DiscoveryWatcher(int? HealthyTroops, long Detection, int Distance);

/// <summary>
/// One layer of a stratified instance, as one Player stands to find it.
/// </summary>
internal sealed record DiscoverableLayer(int LayerNumber, bool HasContents, bool IsLocked);

/// <summary>
/// Whether a Player discovers a MapResource: how hard its tile is searched, the seeded draw against that, and which layer is found next.
/// </summary>
/// <remarks>
/// <para>
/// <c>chance = 1 − (1 − likelihood)^rolls</c>, where one roll is 100 ordinary troops, a Structure or a working Settlement on the tile. See "Discovery" in
/// <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// <para>
/// Pure and deterministic. The draw is keyed on the Game, instance, Player, Round and layer, so a better search in the same Round tests the same draw against a
/// better chance, and a re-run of a pass changes nothing.
/// </para>
/// </remarks>
internal static class MapResourceDiscoveryRules
{
    private const double _SCALE = 1_000;
    private const double _TROOPS_PER_ROLL = 100;

    /// <summary>
    /// What an Observer's distance leaves of its search: all of it on the tile, a half one tile away, a quarter at two.
    /// </summary>
    internal static double DistanceFactor(int distance)
    {
        return distance == 0 ? 1.0 : 1.0 / (2 * distance);
    }

    /// <summary>
    /// How many full rolls the searchers are worth together, which need not be a whole number.
    /// </summary>
    /// <remarks>
    /// Units are pooled before the square root, so splitting a Force changes nothing. The sharpest Detection among those with healthy troops counts for all of them.
    /// </remarks>
    internal static double CountRolls(IReadOnlyCollection<DiscoveryWatcher> watchers, int workingSettlements)
    {
        ArgumentNullException.ThrowIfNull(watchers);

        DiscoveryWatcher[] units = [.. watchers.Where(watcher => watcher.HealthyTroops > 0)];

        double troops = units.Sum(unit => unit.HealthyTroops!.Value * Math.Pow(DistanceFactor(unit.Distance), 2));
        double detection = units.Select(unit => unit.Detection / _SCALE).DefaultIfEmpty(0).Max();
        double structures = watchers.Where(watcher => watcher.HealthyTroops is null).Sum(structure => DistanceFactor(structure.Distance));

        return (detection * Math.Sqrt(troops / _TROOPS_PER_ROLL)) + structures + workingSettlements;
    }

    /// <summary>
    /// A Likelihood with a Player's modifiers applied, held between impossible and certain.
    /// </summary>
    /// <param name="flatValue">The sum of the modifiers' percentage points, scaled by <see cref="ScaledPercent.Scale"/>.</param>
    /// <param name="percentValue">The sum of the modifiers' shares of the base, scaled by <see cref="ScaledPercent.Scale"/>.</param>
    internal static double ModifyLikelihood(decimal likelihood, long flatValue, long percentValue)
    {
        return (double)Math.Clamp(likelihood + (((likelihood * percentValue) + flatValue) / ScaledPercent.Scale), 0m, 1m);
    }

    internal static double ChanceOfDiscovery(double likelihood, double rolls)
    {
        return rolls <= 0 ? 0 : 1 - Math.Pow(1 - likelihood, rolls);
    }

    /// <param name="layerNumber">The layer being found, or 0 for an instance without layers.</param>
    internal static bool IsDiscovered(long gameSeed, int instanceId, int playerId, int roundNumber, int layerNumber, double likelihood, double rolls)
    {
        double draw = GameRandom.Create(gameSeed, RandomPurpose.MapResourceDiscovery, instanceId, playerId, roundNumber, layerNumber).NextDouble();

        return draw < ChanceOfDiscovery(likelihood, rolls);
    }

    /// <summary>
    /// The layer ordinary Observers would find a deposit through: the shallowest that is not empty, or <see langword="null"/> where that one is locked.
    /// </summary>
    /// <remarks>
    /// Nothing while a surveyed layer still has contents, since going deeper into a deposit in use takes a search.
    /// </remarks>
    /// <param name="deepestSurveyed">The deepest layer the Player has surveyed, or 0 where they have not found the deposit.</param>
    internal static int? LayerToObserve(IReadOnlyCollection<DiscoverableLayer> layers, int deepestSurveyed)
    {
        DiscoverableLayer? shallowest = layers.Where(layer => layer.HasContents).MinBy(layer => layer.LayerNumber);

        return shallowest is null || shallowest.IsLocked || shallowest.LayerNumber <= deepestSurveyed ? null : shallowest.LayerNumber;
    }

    /// <summary>
    /// The layer a deliberate search looks for: the next one down, empty or not, or <see langword="null"/> where there is none or it is locked.
    /// </summary>
    /// <remarks>
    /// For a mine to call, with one full roll per Round, and for anything else that comes to search a deposit. Nothing does yet.
    /// </remarks>
    /// <param name="deepestSurveyed">The deepest layer the Player has surveyed, or 0 where they have not found the deposit.</param>
    internal static int? LayerToSearch(IReadOnlyCollection<DiscoverableLayer> layers, int deepestSurveyed)
    {
        DiscoverableLayer? next = layers.FirstOrDefault(layer => layer.LayerNumber == deepestSurveyed + 1);

        return next is null || next.IsLocked ? null : next.LayerNumber;
    }
}
