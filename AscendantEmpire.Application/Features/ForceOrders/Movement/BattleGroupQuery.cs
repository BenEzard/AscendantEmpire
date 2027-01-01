using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Battles;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.ForceOrders.Movement;

/// <summary>
/// Reads the Force that a <see cref="BattleUnit"/> belongs to on the battle map.
/// </summary>
internal static class BattleGroupQuery
{
    /// <summary>
    /// Everything with troops left that stands with the piece as one Force, the piece included.
    /// </summary>
    /// <param name="piece">A deployed piece, with its <see cref="BattleUnit.UnitInstance"/> loaded.</param>
    internal static Task<List<BattleUnit>> GetGroupAsync(AscendantEmpireContext context, BattleUnit piece, CancellationToken cancelToken)
    {
        return context.BattleUnits
            .Include(member => member.UnitInstance)
            .Where(member => member.BattleId == piece.BattleId && member.BattleGroupNumber == piece.BattleGroupNumber && member.BattleMapTileId == piece.BattleMapTileId)
            .Where(member => member.UnitInstance.CommandId == piece.UnitInstance.CommandId)
            .Where(member => member.HealthyCount + member.InjuredCount > 0)
            .OrderBy(member => member.Id)
            .ToListAsync(cancelToken);
    }
}
