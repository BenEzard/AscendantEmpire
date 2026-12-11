using System.Linq.Expressions;

using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Application.Features.Maps.Depletion.Classes;

/// <summary>
/// Whether a tile is managed land - owned by a Player and not occupied - or wild land.
/// </summary>
/// <remarks>
/// Managed land gives its full yield every Round and never depletes; wild land depletes and regrows. Derived from the ownership and occupation columns, with
/// ownership by any route counting. See "Managed and wild land" in <c>docs/design/campaign-map/tile-yield.md</c>.
/// </remarks>
internal static class ManagedLand
{
    public static readonly Expression<Func<CampaignMap, bool>> IS_MANAGED = tile => tile.OwnedByPlayerId != null && tile.OccupiedByPlayerId == null;

    public static bool IsManaged(int? ownedByPlayerId, int? occupiedByPlayerId)
    {
        return ownedByPlayerId is not null && occupiedByPlayerId is null;
    }

    /// <summary>
    /// Whether the tile is managed land of <paramref name="playerId"/>'s own.
    /// </summary>
    public static bool IsManagedBy(int playerId, int? ownedByPlayerId, int? occupiedByPlayerId)
    {
        return ownedByPlayerId == playerId && occupiedByPlayerId is null;
    }

    /// <summary>
    /// The Settlement whose territory the tile is to <paramref name="playerId"/>, or <see langword="null"/> where it is not their Settlement territory.
    /// </summary>
    /// <remarks>
    /// That Settlement decides two things for a Force of the Player's there: its bank network is the one the Force can reach, and its harvest is why the Force
    /// does not eat from the tile. Nowhere else does a Force reach a bank.
    /// </remarks>
    public static int? SettlementTerritoryOf(int playerId, int? ownedByPlayerId, int? occupiedByPlayerId, int? ownedBySettlementId)
    {
        return IsManagedBy(playerId, ownedByPlayerId, occupiedByPlayerId) ? ownedBySettlementId : null;
    }
}
