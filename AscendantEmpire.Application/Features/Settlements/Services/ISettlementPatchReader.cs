using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Classes;

namespace AscendantEmpire.Application.Features.Settlements.Services;

/// <summary>
/// Reads the MapResource patches a Player's Settlements can harvest on given territory tiles.
/// </summary>
/// <remarks>
/// The same gates as Take Resources (discovery, research, yield switches, a bankable Asset), but Distributions are read too, since a Settlement fells Timber where a
/// Force cannot. Reads through the caller's context.
/// </remarks>
internal interface ISettlementPatchReader
{
    /// <summary>
    /// The harvestable patches on each tile, keyed by <c>CampaignMapId</c> and in slot order. A tile with none is absent.
    /// </summary>
    Task<IReadOnlyDictionary<int, IReadOnlyList<SettlementPatch>>> GetPatchesAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<PatchTile> tiles,
        CancellationToken cancelToken = default);
}
