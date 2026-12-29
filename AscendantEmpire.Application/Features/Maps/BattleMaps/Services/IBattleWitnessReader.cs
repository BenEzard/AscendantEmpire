using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Services;

/// <summary>
/// Answers which Players could see a step on a battle map.
/// </summary>
/// <remarks>
/// The battle counterpart of <c>IWitnessService</c>, with the same rule for who counts: the acting Player's whole coalition is left out, and what one member of another coalition sees, all of its
/// members see. There is no spotting or fidelity on a battle map, so watching the tile is enough.
/// </remarks>
internal interface IBattleWitnessReader
{
    /// <summary>
    /// The Players who can see either tile from where their Forces in the Battle stand now, in id order.
    /// </summary>
    Task<IReadOnlyList<BattleStepWitness>> GetWitnessesAsync(
        AscendantEmpireContext context,
        int gameId,
        int battleId,
        int actingPlayerId,
        BattleMapTerrain terrain,
        int fromTileId,
        int toTileId,
        CancellationToken cancelToken = default);
}
