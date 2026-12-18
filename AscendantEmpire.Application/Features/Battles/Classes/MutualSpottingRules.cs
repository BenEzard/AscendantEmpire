using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;

namespace AscendantEmpire.Application.Features.Battles.Classes;

/// <summary>
/// A Force standing on a campaign tile, as the mutual-spotting rule sees it.
/// </summary>
internal sealed record TileForce(ForceKey Force, int PlayerId);

/// <summary>
/// That a Player has spotted a Force, and when, ordered as <c>PlayerSpottedForce</c> orders its stamps.
/// </summary>
internal sealed record ForceSpotting(int PlayerId, ForceKey Force, int Round, int? PlayerTurnId, int TurnSequence);

/// <summary>
/// The Battle mutual spotting starts on a tile: the Force spotted first defends, and the Force that spotted it attacks.
/// </summary>
internal sealed record MutualSpottingBattle(ForceKey AttackingForce, int AttackerPlayerId, ForceKey DefendingForce, int DefenderPlayerId);

/// <summary>
/// Decides whether opposing Forces on one tile have spotted each other, and if so who attacks.
/// </summary>
/// <remarks>
/// <para>
/// Two Forces of different Players are mutually spotted when each Player has spotted the other's Force. Of every such pair on the tile, the Force spotted earliest defends, and its partner in that
/// pair attacks. See "Spotting and battle" in <c>docs/design/campaign-map/vision.md</c>.
/// </para>
/// <para>
/// Two Forces spotted at the same moment (both by one start-of-Round roll, say) are told apart by their keys, Units before Commands and then by id, so the answer never depends on the order
/// the rows were read in.
/// </para>
/// <para>Pure: the caller reads the Forces and their spotted rows, and this only weighs them.</para>
/// </remarks>
internal static class MutualSpottingRules
{
    /// <returns>The Battle to start, or <see langword="null"/> when no two opposing Forces on the tile have spotted each other.</returns>
    internal static MutualSpottingBattle? FindBattle(IReadOnlyCollection<TileForce> forces, IReadOnlyCollection<ForceSpotting> spottings)
    {
        ArgumentNullException.ThrowIfNull(forces);
        ArgumentNullException.ThrowIfNull(spottings);

        List<TileForce> distinctForces = [.. forces.DistinctBy(force => force.Force).OrderBy(force => force.Force.Kind).ThenBy(force => force.Force.Id)];

        Dictionary<(int PlayerId, ForceKey Force), ForceSpotting> spottingByPlayerAndForce = spottings
            .GroupBy(spotting => (spotting.PlayerId, spotting.Force))
            .ToDictionary(group => group.Key, group => group.OrderBy(spotting => spotting, _STAMP_ORDER).First());

        (ForceSpotting Spotting, TileForce Defender, TileForce Attacker)? earliest = null;

        for (int first = 0; first < distinctForces.Count; first++)
        {
            for (int second = first + 1; second < distinctForces.Count; second++)
            {
                TileForce one = distinctForces[first];
                TileForce other = distinctForces[second];

                if (one.PlayerId == other.PlayerId
                    || !spottingByPlayerAndForce.TryGetValue((other.PlayerId, one.Force), out ForceSpotting? oneSpotted)
                    || !spottingByPlayerAndForce.TryGetValue((one.PlayerId, other.Force), out ForceSpotting? otherSpotted))
                {
                    continue;
                }

                // Ties go to the lower key, which is the first of the pair.
                (ForceSpotting Spotting, TileForce Defender, TileForce Attacker) candidate = _STAMP_ORDER.Compare(otherSpotted, oneSpotted) < 0
                    ? (otherSpotted, other, one)
                    : (oneSpotted, one, other);

                if (earliest is null || _STAMP_ORDER.Compare(candidate.Spotting, earliest.Value.Spotting) < 0)
                {
                    earliest = candidate;
                }
            }
        }

        if (earliest is not { } battle)
        {
            return null;
        }

        return new MutualSpottingBattle(battle.Attacker.Force, battle.Attacker.PlayerId, battle.Defender.Force, battle.Defender.PlayerId);
    }

    /// <summary>
    /// Round, then the start-of-Round roll before any Turn, then Turn, then sequence: the order <c>SpottingService</c> keeps the earliest stamp by.
    /// </summary>
    private static readonly Comparer<ForceSpotting> _STAMP_ORDER = Comparer<ForceSpotting>.Create((left, right) =>
    {
        int byRound = left.Round.CompareTo(right.Round);

        if (byRound != 0)
        {
            return byRound;
        }

        int byTurn = (left.PlayerTurnId ?? 0).CompareTo(right.PlayerTurnId ?? 0);

        return byTurn != 0 ? byTurn : left.TurnSequence.CompareTo(right.TurnSequence);
    });
}
