using AscendantEmpire.Application.Helpers.Randomness;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;

/// <summary>
/// One Unit of a Force being rolled for, reduced to what its exposure needs.
/// </summary>
/// <param name="TotalVisibility">The template's <c>TotalVisibility</c>, fixed-point at Scale 1,000.</param>
internal sealed record SpottingUnit(int HealthyTroops, int InjuredTroops, long TotalVisibility, bool IsConspicuous, bool TookNoActions);

/// <summary>
/// A Force being rolled for: a Command, or a Unit in no Command, and the tile it stands on.
/// </summary>
/// <param name="Kind"><see cref="RecordType.Unit"/> or <see cref="RecordType.Command"/>.</param>
internal sealed record SpottingSubject(RecordType Kind, int Id, BiomeType BiomeType, CampaignMapGeographyType GeographyType, IReadOnlyCollection<SpottingUnit> Units);

/// <summary>
/// One Observer of the rolling coalition that has the Force in Sight.
/// </summary>
/// <param name="HealthyTroops">Null for a Structure, which watches as a fixed number of troops instead.</param>
/// <param name="Detection">Fixed-point at Scale 1,000.</param>
/// <param name="Distance">Tiles between the Observer and the Force, Chebyshev and wrap-aware.</param>
internal sealed record SpottingWatcher(RecordType RecordType, int? HealthyTroops, long Detection, int Distance);

/// <summary>
/// Whether a coalition spots an enemy Force in its Sight: the chance per Round, and the seeded roll against it.
/// </summary>
/// <remarks>
/// <para>
/// <c>chance = 1 − e^(−k × exposure × √(watching ÷ 100))</c>. Exposure is how conspicuous the Force is; watching is how hard the coalition is looking, pooled
/// across every Observer with the Force in Sight. See "The chance of being spotted" in <c>docs/design/campaign-map/vision.md</c>.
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
    /// Calibrates the curve so exposure 100 against watching 100 (100 troops that acted on open ground, watched by 100 troops one tile away) is a 30% chance.
    /// </summary>
    /// <remarks>
    /// At that point the exponent is <c>−k × 100 × √1</c>, and <c>1 − e^(−k × 100) = 0.3</c> solves to <c>k = −ln(0.7) ÷ 100</c>.
    /// </remarks>
    private static readonly double _K = -Math.Log(0.7) / 100;

    private const double _MIN_DESIGN_MULTIPLIER = 0.1;
    private const double _TOOK_NO_ACTIONS_FACTOR = 0.5;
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
    /// </list>
    /// </remarks>
    internal static double ExposureOf(SpottingSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);

        double troops = subject.Units.Sum(unit => (unit.HealthyTroops + unit.InjuredTroops) * Math.Max(1 + (unit.TotalVisibility / _SCALE), _MIN_DESIGN_MULTIPLIER));
        double actions = subject.Units.Count > 0 && subject.Units.All(unit => unit.TookNoActions) ? _TOOK_NO_ACTIONS_FACTOR : 1.0;

        return troops * BiomeConcealment(subject.BiomeType) * GeographyConcealment(subject.GeographyType) * actions;
    }

    /// <summary>
    /// How hard the coalition is looking, summed over every Observer with the Force in Sight.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Each Observer looks with its healthy troops; the injured are not keeping watch. A Structure has no troops, and watches as a fixed 50.</item>
    /// <item>Those troops are scaled by the Observer's Detection, so trained scouts count for more than the same number of farmers.</item>
    /// <item>Distance thins the watch: one tile away counts in full, two tiles half, three a third. Sharing the Force's tile counts double.</item>
    /// </list>
    /// </remarks>
    internal static double PooledWatching(IEnumerable<SpottingWatcher> watchers)
    {
        ArgumentNullException.ThrowIfNull(watchers);

        return watchers.Sum(watcher =>
        {
            int troops = watcher.RecordType == RecordType.Structure ? _STRUCTURE_WATCHING_TROOPS : watcher.HealthyTroops ?? 0;
            double distanceFactor = watcher.Distance == 0 ? _SAME_TILE_FACTOR : 1.0 / watcher.Distance;

            return troops * (watcher.Detection / _SCALE) * distanceFactor;
        });
    }

    /// <summary>
    /// The chance, per Round, that the watchers spot the Force.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>1 − e^(−x)</c> climbs towards certainty without reaching it, so a larger or more exposed Force is always likelier to be seen but never certain. The
    /// watching is square-rooted so it has diminishing returns: four times the watchers give twice the effect, not four times.
    /// </para>
    /// <para>
    /// Certain for a conspicuous Force that anybody has in Sight, which is a rule rather than a large Visibility so no camouflage can cancel it.
    /// </para>
    /// </remarks>
    internal static double ChanceOfBeingSpotted(SpottingSubject subject, IEnumerable<SpottingWatcher> watchers)
    {
        ArgumentNullException.ThrowIfNull(subject);

        List<SpottingWatcher> watching = [.. watchers];

        if (watching.Count == 0)
        {
            return 0;
        }

        if (subject.Units.Any(unit => unit.IsConspicuous))
        {
            return 1.0;
        }

        double pooled = PooledWatching(watching);

        if (pooled <= 0)
        {
            return 0;
        }

        return 1 - Math.Exp(-_K * ExposureOf(subject) * Math.Sqrt(pooled / 100));
    }

    /// <summary>
    /// Rolls the seeded draw for this Force, coalition and Round against the chance of it being spotted.
    /// </summary>
    /// <param name="coalitionKey">The lowest Player id among the coalition's members, so a solo Player rolls under their own id.</param>
    internal static bool IsSpotted(long gameSeed, int roundNumber, int coalitionKey, SpottingSubject subject, IEnumerable<SpottingWatcher> watchers)
    {
        ArgumentNullException.ThrowIfNull(subject);

        double draw = GameRandom.Create(gameSeed, RandomPurpose.Spotting, roundNumber, coalitionKey, (long)subject.Kind, subject.Id).NextDouble();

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
