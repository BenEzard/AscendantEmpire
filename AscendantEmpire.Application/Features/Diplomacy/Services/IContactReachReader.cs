using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Diplomacy.Services;

/// <summary>
/// The one read path for whom a Player could introduce themselves to from a tile.
/// </summary>
internal interface IContactReachReader
{
    /// <summary>
    /// The Players not yet met who are in reach of each tile, on it or beside it. A tile with nobody in reach is left out.
    /// </summary>
    /// <remarks>
    /// Costs one query once everybody has been met, since the toolbar asks on every click. Sight is only worked out where an unmet Player holds land nearby.
    /// </remarks>
    Task<IReadOnlyDictionary<int, IReadOnlySet<int>>> GetPlayersInReachAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<int> campaignMapTileIds,
        CancellationToken cancelToken = default);
}
