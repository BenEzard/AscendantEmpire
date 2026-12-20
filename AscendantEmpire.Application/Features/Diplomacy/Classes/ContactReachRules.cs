namespace AscendantEmpire.Application.Features.Diplomacy.Classes;

/// <summary>
/// A Force within reach of somebody trying to make contact.
/// </summary>
/// <param name="IsSpotted">Whether the Player making contact has spotted it.</param>
internal sealed record ReachForce(int PlayerId, bool IsSpotted);

/// <summary>
/// A tile within reach of somebody trying to make contact.
/// </summary>
/// <param name="OwnerPlayerId">Who owns the land. A claim alone does not count.</param>
/// <param name="StructureOwnerPlayerIds">Whose standing Structures are on it.</param>
/// <param name="IsInSight">Whether the Player making contact can see it now.</param>
internal sealed record ReachTile(int? OwnerPlayerId, IReadOnlyCollection<int> StructureOwnerPlayerIds, bool IsInSight);

/// <summary>
/// Decides whom a Force is close enough to introduce itself to.
/// </summary>
/// <remarks>
/// Only what the Player can already see counts, so nothing offered or refused on the strength of this can give away a hidden Force or unseen land.
/// </remarks>
internal static class ContactReachRules
{
    internal static IReadOnlySet<int> FindPlayersInReach(IReadOnlySet<int> unmetPlayerIds, IReadOnlyCollection<ReachForce> forces, IReadOnlyCollection<ReachTile> tiles)
    {
        ArgumentNullException.ThrowIfNull(unmetPlayerIds);
        ArgumentNullException.ThrowIfNull(forces);
        ArgumentNullException.ThrowIfNull(tiles);

        IEnumerable<int> throughForces = forces.Where(force => force.IsSpotted).Select(force => force.PlayerId);

        IEnumerable<int> throughLand = tiles
            .Where(tile => tile.IsInSight)
            .SelectMany(tile => tile.OwnerPlayerId is int ownerPlayerId ? tile.StructureOwnerPlayerIds.Append(ownerPlayerId) : tile.StructureOwnerPlayerIds);

        return throughForces.Concat(throughLand).Where(unmetPlayerIds.Contains).ToHashSet();
    }
}
