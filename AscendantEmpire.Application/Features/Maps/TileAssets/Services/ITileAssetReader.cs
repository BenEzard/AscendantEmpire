using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;

namespace AscendantEmpire.Application.Features.Maps.TileAssets.Services;

/// <summary>
/// Reads the dropped Asset piles lying on campaign map tiles, as they really are.
/// </summary>
/// <remarks>
/// <para>
/// The truth, with no sight applied, so it is for callers whose Forces stand on the tile - the Manage Cargo button, its dialog and its order - and for the
/// map read once it has decided which tiles the Player can see.
/// </para>
/// <para>
/// Reads through the caller's context, untracked.
/// </para>
/// </remarks>
internal interface ITileAssetReader
{
    /// <summary>
    /// The piles on each of <paramref name="campaignMapIds"/>, keyed by tile and in ascending Asset id. A tile with no pile is absent.
    /// </summary>
    Task<IReadOnlyDictionary<int, IReadOnlyCollection<TileAssetPile>>> GetForTilesAsync(
        AscendantEmpireContext context,
        int gameId,
        IReadOnlyCollection<int> campaignMapIds,
        CancellationToken cancelToken = default);
}
