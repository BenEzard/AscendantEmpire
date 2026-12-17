using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementExpansionOrder;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// The reads both expansion-order handlers share: which Settlement the caller may order, what is stored for it, and the contract the order is returned as.
/// </summary>
internal static class SettlementExpansionOrderQueries
{
    /// <summary>
    /// The tile a finished Settlement the Player holds stands on, or <see langword="null"/> where it is a rival's, razed, unfinished or not in the Game.
    /// </summary>
    /// <remarks>All four read alike, so the endpoints cannot be used to learn where a rival's Settlements are.</remarks>
    public static async Task<int?> FindHeldSettlementTileAsync(AscendantEmpireContext context, int gameId, int playerId, int settlementId, CancellationToken cancelToken)
    {
        return await context.Settlements
            .AsNoTracking()
            .WhereComplete()
            .Where(settlement => settlement.Id == settlementId && settlement.GameId == gameId)
            .Where(settlement => settlement.StructureInstance.OwnedByPlayerId == playerId && settlement.StructureInstance.RemovedOnTurnId == null)
            .Select(settlement => (int?)settlement.StructureInstance.CampaignMapTileId)
            .FirstOrDefaultAsync(cancelToken);
    }

    public static async Task<List<ExpansionTileRow>> GetStoredAsync(AscendantEmpireContext context, int settlementId, CancellationToken cancelToken)
    {
        return await context.SettlementExpansionTiles
            .AsNoTracking()
            .Where(tile => tile.SettlementId == settlementId)
            .Select(tile => new ExpansionTileRow(tile.CampaignMapId, tile.ExpansionOrder, tile.Status))
            .ToListAsync(cancelToken);
    }

    public static async Task<HashSet<int>> GetTerritoryTileIdsAsync(AscendantEmpireContext context, int gameId, int settlementId, CancellationToken cancelToken)
    {
        List<int> tileIds = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == gameId && tile.OwnedBySettlementId == settlementId)
            .Select(tile => tile.CampaignMapId)
            .ToListAsync(cancelToken);

        return [.. tileIds];
    }

    public static SettlementExpansionOrder ToContract(int settlementId, IReadOnlyList<ExpansionTileRow> rows, CampaignMapGeometry geometry)
    {
        return new SettlementExpansionOrder
        {
            SettlementId = settlementId,
            Tiles = [.. rows.Select(row =>
            {
                var coord = geometry.GetCoord(row.CampaignMapId);

                return new SettlementExpansionTile { X = coord.X, Y = coord.Y, Order = row.ExpansionOrder, Status = row.Status };
            })]
        };
    }
}
