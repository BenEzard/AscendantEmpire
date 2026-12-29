using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

namespace AscendantEmpire.Application.Features.ForceOrders.Movement;

/// <summary>
/// One step on a battle map, from a tile to one of the eight around it.
/// </summary>
/// <param name="Beside">The two tiles that share an edge with both ends of a diagonal step. Required for a diagonal, and ignored for a straight step.</param>
internal sealed record BattleStep(BattleMapTerrainTile Origin, BattleMapTerrainTile Target, (BattleMapTerrainTile First, BattleMapTerrainTile Second)? Beside = null)
{
    /// <summary>Whether the step is one of the four diagonals.</summary>
    public bool IsDiagonal => Origin.X != Target.X && Origin.Y != Target.Y;
}
