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
}
