using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Domain.Entities.Battles;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Services;

/// <summary>
/// Reads the saved battle map of a campaign tile, with its trees.
/// </summary>
/// <remarks>
/// Returns the whole map with no regard to who is asking. A caller answering a Player has to hold back what they have not explored.
/// </remarks>
internal interface IBattleMapTerrainReader
{
    /// <summary>
    /// The battle map of the campaign tile at the given coordinates. Not found when there is none, or it is not finished.
    /// </summary>
    Task<ServiceResult<BattleMapTerrain>> GetAsync(AscendantEmpireContext context, int gameId, int x, int y, CancellationToken cancelToken = default);

    /// <summary>
    /// The battle map a Battle is fought on. A Battle always has one, so failing to read it is logged as an error.
    /// </summary>
    Task<ServiceResult<BattleMapTerrain>> GetForBattleAsync(AscendantEmpireContext context, Battle battle, CancellationToken cancelToken = default);
}
