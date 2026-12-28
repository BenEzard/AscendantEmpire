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
    /// The direction of the latest step that brought each attacking Unit onto the tile, keyed by Unit id.
    /// </summary>
    /// <remarks>
    /// A Unit with no recorded step takes the direction of the attacker that stepped there last, so that it never opens another edge by itself. When none has one, they all get North.
    /// </remarks>
    Task<IReadOnlyDictionary<int, MoveDirection>> GetEntryDirectionsAsync(
        AscendantEmpireContext context,
        int gameId,
        int campaignMapTileId,
        IReadOnlyCollection<int> attackingUnitIds,
        GameContext gameInfo,
        CancellationToken cancelToken = default);
}
