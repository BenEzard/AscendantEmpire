using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.TileAssets.Services;

/// <summary>
/// Puts down what a Force dropped on its tile: into the dropper's own Settlement, back into a matching MapResource, or loose as a pile.
/// </summary>
/// <remarks>
/// <para>
/// Each Asset goes as far down that order as it has to. A Settlement whose network fills partway passes the rest on, so nothing dropped is lost to a full
/// store; only the fraction of a unit a pile cannot hold is discarded.
/// </para>
/// <para>
/// Stages its changes on the caller's context and never saves, so the drop commits or rolls back with the order that made it.
/// </para>
/// </remarks>
internal interface ITileAssetDropService
{
    Task<ServiceResult<TileAssetDropOutcome>> DropAsync(AscendantEmpireContext context, TileAssetDrop drop, CancellationToken cancelToken = default);

    /// <summary>
    /// Whether a drop by this player on territory of <paramref name="settlementId"/> is offered to that Settlement's store before the ground.
    /// </summary>
    /// <remarks>The same test <see cref="DropAsync"/> makes, so a dialog labelling its drop target by it agrees with the drop about where it goes first.</remarks>
    Task<bool> BanksIntoSettlementAsync(AscendantEmpireContext context, int gameId, int playerId, int? settlementId, CancellationToken cancelToken = default);
}
