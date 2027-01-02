using AscendantEmpire.Application.Helpers.Randomness;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;

/// <summary>
/// One Unit of a Force being rolled for, reduced to what its exposure needs.
/// </summary>
/// <param name="TotalVisibility">The template's <c>TotalVisibility</c>, fixed-point at Scale 1,000.</param>
internal sealed record SpottingUnit(int HealthyTroops, int InjuredTroops, long TotalVisibility, bool IsConspicuous, bool TookNoActions);

/// <summary>
/// A Force being rolled for, and the tile it stands on.
/// </summary>
/// <param name="Modes">Every Movement Mode it counts as being in.</param>
internal sealed record SpottingSubject(int CommandId, BiomeType BiomeType, CampaignMapGeographyType GeographyType, IReadOnlyCollection<SpottingUnit> Units, MovementModes Modes);

/// <summary>
/// One Observer of the rolling coalition that has the Force in Sight.
/// </summary>
/// <param name="HealthyTroops">Null for a Structure, which watches as a fixed number of troops instead.</param>
/// <param name="Detection">Fixed-point at Scale 1,000.</param>
/// <param name="Distance">Tiles between the Observer and the Force, Chebyshev and wrap-aware.</param>
/// <param name="Modes">Every Movement Mode its Force counts as being in, or none for a Structure.</param>
internal sealed record SpottingWatcher(RecordType RecordType, int? HealthyTroops, long Detection, int Distance, MovementModes Modes);

/// <summary>
/// Whether a coalition spots an enemy Force in its Sight: the chance per Round, and the seeded roll against it.
/// </summary>
/// <remarks>
/// <para>
/// <c>chance = 1 − e^(−k × exposure × detection × √(watching ÷ 100))</c>. Exposure is how conspicuous the Force is; watching is how many eyes the coalition
/// has on it, pooled across every Observer with the Force in Sight; detection is how sharp the best of those eyes are. See "The chance of being spotted" in <c>docs/design/campaign-map/vision.md</c>.
/// </para>
/// <para>
/// Pure and deterministic, in the pattern of <see cref="FieldOfView"/>: the roll is seeded from the Game, the Round, the coalition and the Force, so the same
/// Force against the same coalition in the same Round always draws the same number. Leaving and re-entering Sight cannot re-roll, and a re-run of a pass
/// changes nothing already decided.
/// </para>
/// </remarks>
internal static class SpottingRules
{
    /// <summary>
    /// Calibrates the curve so exposure 100 against watching 100 at Detection 1 (100 troops that acted on open ground, watched by 100 ordinary troops one tile
    /// away) is a 30% chance.
    /// </summary>
    /// <remarks>
    /// At that point the exponent is <c>−k × 100 × 1 × √1</c>, and <c>1 − e^(−k × 100) = 0.3</c> solves to <c>k = −ln(0.7) ÷ 100</c>.
    /// </remarks>
    private static readonly double _K = -Math.Log(0.7) / 100;

    private const double _MIN_DESIGN_MULTIPLIER = 0.1;
    private const double _TOOK_NO_ACTIONS_FACTOR = 0.5;
    private const double _FORCED_MARCH_EXPOSURE_FACTOR = 2.0;
    private const double _STEALTH_EXPOSURE_FACTOR = 0.4;
    private const double _FORCED_MARCH_DETECTION_FACTOR = 0.5;
    private const double _SAME_TILE_FACTOR = 2.0;
    private const int _STRUCTURE_WATCHING_TROOPS = 50;
    private const double _SCALE = 1_000;

    /// <summary>
    /// How conspicuous the Force is: its headcount, scaled by its designs, the cover of its tile, and whether it took no actions.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Every troop counts, injured as well as healthy: the wounded are just as easy to see.</item>
    /// <item>
    /// Each Unit's troops are scaled by <c>1 + TotalVisibility</c>, so a design with +0.5 Visibility counts as half as many troops again and camouflage
    /// at −0.5 as half. The multiplier never drops below 0.1, so no camouflage makes a Force invisible.
    /// </item>
    /// <item>Thick biomes and rough geography hide a Force: their concealment factors multiply, so a Force in hilly forest is harder to see than in either alone.</item>
    /// <item>A Force whose every Unit took no actions this Turn is half as conspicuous. One Unit that acted gives the whole Force away.</item>
    /// <item>The most visible of its Movement Modes counts: a Forced March makes it more conspicuous, and Stealth hides it only when it has acted in no other.</item>
    /// </list>
    /// </remarks>
    internal static double ExposureOf(SpottingSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);

        double troops = subject.Units.Sum(unit => (unit.HealthyTroops + unit.InjuredTroops) * Math.Max(1 + (unit.TotalVisibility / _SCALE), _MIN_DESIGN_MULTIPLIER));
        double actions = subject.Units.Count > 0 && subject.Units.All(unit => unit.TookNoActions) ? _TOOK_NO_ACTIONS_FACTOR : 1.0;

        return troops * BiomeConcealment(subject.BiomeType) * GeographyConcealment(subject.GeographyType) * actions * ModeExposure(subject.Modes);
    }

    /// <summary>
    /// How many eyes the coalition has on the Force, summed over every Observer with it in Sight.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Each Observer looks with its healthy troops; the injured are not keeping watch. A Structure has no troops, and watches as a fixed 50.</item>
    /// <item>Distance thins the watch: one tile away counts in full, two tiles half, three a third. Sharing the Force's tile counts double.</item>
    /// </list>
    /// <para>How sharp those eyes are is <see cref="BestDetection"/>, kept apart so it scales the chance directly instead of being square-rooted with the headcount.</para>
    /// </remarks>
    internal static double PooledWatching(IEnumerable<SpottingWatcher> watchers)
    {
        ArgumentNullException.ThrowIfNull(watchers);

        return watchers.Sum(watcher => WatchingTroops(watcher) * (watcher.Distance == 0 ? _SAME_TILE_FACTOR : 1.0 / watcher.Distance));
    }

    /// <summary>
    /// The sharpest Detection among the Observers actually keeping watch: the eyes that notice first set what the whole watch can see.
    /// </summary>
    /// <remarks>
    /// An Observer with no healthy troops is not keeping watch, so its Detection counts for nothing. This is what lets one scout attached to an army raise the
    /// whole army's watch. An Observer that has Forced Marched looks with half its Detection.
    /// </remarks>
    internal static double BestDetection(IEnumerable<SpottingWatcher> watchers)
    {
        ArgumentNullException.ThrowIfNull(watchers);

        return watchers.Where(watcher => WatchingTroops(watcher) > 0).Select(watcher => watcher.Detection / _SCALE * ModeDetection(watcher.Modes)).DefaultIfEmpty(0).Max();
    }

    /// <summary>
    /// The chance, per Round, that the watchers spot the Force.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>1 − e^(−x)</c> climbs towards certainty without reaching it, so a larger or more exposed Force is always likelier to be seen but never certain. The
    /// watching is square-rooted so it has diminishing returns: four times the watchers give twice the effect, not four times. Detection is not, so a scout
    /// with Detection 10 watches like 100 ordinary troops.
    /// </para>
    /// <para>
    /// Certain for a conspicuous or Unafraid Force that anybody is keeping watch on, which is a rule rather than a large Visibility so no camouflage can cancel it.
    /// </para>
    /// </remarks>
    internal static double ChanceOfBeingSpotted(SpottingSubject subject, IEnumerable<SpottingWatcher> watchers)
    {
        ArgumentNullException.ThrowIfNull(subject);

        List<SpottingWatcher> watching = [.. watchers];

        double pooled = PooledWatching(watching);
        double detection = BestDetection(watching);

        if (pooled <= 0 || detection <= 0)
        {
            return 0;
        }

        if (subject.Modes.HasFlag(MovementModes.Unafraid) || subject.Units.Any(unit => unit.IsConspicuous))
        {
            return 1.0;
        }

        return 1 - Math.Exp(-_K * ExposureOf(subject) * detection * Math.Sqrt(pooled / 100));
    }

    /// <summary>
    /// How much the most visible of a Force's modes scales its exposure. Unafraid is certain rather than a factor, so it is settled elsewhere.
    /// </summary>
    private static double ModeExposure(MovementModes modes)
    {
        if (modes.HasFlag(MovementModes.ForcedMarch))
        {
            return _FORCED_MARCH_EXPOSURE_FACTOR;
        }

        return modes == MovementModes.Stealth ? _STEALTH_EXPOSURE_FACTOR : 1.0;
    }

    /// <summary>
    /// The lowest share of its Detection that any of an Observer's modes leaves it.
    /// </summary>
    private static double ModeDetection(MovementModes modes)
    {
        return modes.HasFlag(MovementModes.ForcedMarch) ? _FORCED_MARCH_DETECTION_FACTOR : 1.0;
    }

    private static int WatchingTroops(SpottingWatcher watcher)
    {
        return watcher.RecordType == RecordType.Structure ? _STRUCTURE_WATCHING_TROOPS : watcher.HealthyTroops ?? 0;
    }

    /// <summary>
    /// Rolls the seeded draw for this Force, coalition and Round against the chance of it being spotted.
    /// </summary>
    /// <param name="coalitionKey">The lowest Player id among the coalition's members, so a solo Player rolls under their own id.</param>
    internal static bool IsSpotted(long gameSeed, int roundNumber, int coalitionKey, SpottingSubject subject, IEnumerable<SpottingWatcher> watchers)
    {
        ArgumentNullException.ThrowIfNull(subject);

        // The record type stays in the seed, because dropping it would change the rolls of games under way.
        double draw = GameRandom.Create(gameSeed, RandomPurpose.Spotting, roundNumber, coalitionKey, (long)RecordType.Command, subject.CommandId).NextDouble();

        return draw < ChanceOfBeingSpotted(subject, watchers);
    }

    /// <summary>
    /// The share of a Force's exposure its biome leaves visible: 1 on open ground, less under trees.
    /// </summary>
    private static double BiomeConcealment(BiomeType biome)
    {
        return biome switch
        {
            BiomeType.Woodland => 0.6,
            BiomeType.Forest => 0.4,
            BiomeType.Jungle => 0.3,
            _ => 1.0,
        };
    }

    /// <summary>
    /// The share of a Force's exposure its geography leaves visible: 1 on the flat, less in broken ground.
    /// </summary>
    private static double GeographyConcealment(CampaignMapGeographyType geography)
    {
        return geography switch
        {
            CampaignMapGeographyType.Hilly => 0.7,
            CampaignMapGeographyType.Mountainous => 0.5,
            _ => 1.0,
        };
    }
}
