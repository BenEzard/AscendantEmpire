using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Maps;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Services;

/// <summary>
/// Works out which tiles of a saved Battle Map have a tree, from the timber left on the campaign map and the clusters on open ground.
/// </summary>
/// <remarks>
/// Trees are never stored, so each read shows the timber as it stands now. Reads through the caller's context.
/// </remarks>
internal interface IBattleMapTreeReader
{
    /// <summary>
    /// Whether each tile of the Battle Map has a tree, in the order of <paramref name="biomes"/>.
    /// </summary>
    /// <param name="campaignMapId">The campaign tile the Battle Map belongs to.</param>
    /// <param name="biomes">The Battle Map's saved campaign biomes, row by row.</param>
    /// <param name="battleMapBiomes">The Battle Map's saved ground cover, in the same order.</param>
    /// <returns>Not found when the Game has no such tile.</returns>
    Task<ServiceResult<IReadOnlyList<bool>>> GetTreesAsync(
        AscendantEmpireContext context,
        int gameId,
        int campaignMapId,
        IReadOnlyList<BiomeType> biomes,
        IReadOnlyList<BattleMapBiomeType> battleMapBiomes,
        CancellationToken cancelToken = default);
}
