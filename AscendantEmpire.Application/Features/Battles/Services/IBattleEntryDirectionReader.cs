using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Battles.Services;

/// <summary>
/// Reads which way attackers already standing on a tile came onto it, which decides their edge of the battle map.
/// </summary>
internal interface IBattleEntryDirectionReader
{
    /// <summary>
    /// The direction of the latest step that brought one of the attacking Units onto the tile, or North when none of them stepped there.
    /// </summary>
    Task<MoveDirection> GetEntryDirectionAsync(
        AscendantEmpireContext context,
        int gameId,
        int campaignMapTileId,
        IReadOnlyCollection<int> attackingUnitIds,
        GameContext gameInfo,
        CancellationToken cancelToken = default);
}
