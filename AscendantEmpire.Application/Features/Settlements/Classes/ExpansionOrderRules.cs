using AscendantEmpire.Domain.Enums.Settlements;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>One numbered tile of a Settlement's expansion order.</summary>
internal sealed record ExpansionTileRow(int CampaignMapId, int ExpansionOrder, SettlementExpansionStatus Status);

/// <summary>One tile the player asked for, by world coordinate, with the tile id it resolves to, or <see langword="null"/> where it is off the map.</summary>
internal readonly record struct ExpansionTileRequest(int X, int Y, int? CampaignMapId);

/// <summary>
/// The rules of a Settlement's expansion order: how a stored order reads against the territory as it stands, and what a replacement may write.
/// </summary>
/// <remarks>
/// <para>
/// <b>The Settlement's own tile is always 1.</b> It is written on completion, but a Settlement completed before the order existed has no row, so the read puts it
/// first whatever is stored, as Harvested until a harvest writes its row.
/// </para>
/// <para>
/// <b>Ownership is read, never implied.</b> A stored tile the Settlement no longer owns is left out and the numbers closed up, rather than every ownership write having to
/// remember the order. The next save rewrites the list without it.
/// </para>
/// </remarks>
internal static class ExpansionOrderRules
{
    /// <summary>
    /// The order as the player sees it: the Settlement's own tile as 1, then each stored tile still in its territory, renumbered from 2.
    /// </summary>
    public static IReadOnlyList<ExpansionTileRow> Read(int settlementTileId, IReadOnlyCollection<ExpansionTileRow> stored, IReadOnlySet<int> territoryTileIds)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(territoryTileIds);

        IEnumerable<ExpansionTileRow> picks = stored
            .Where(row => row.CampaignMapId != settlementTileId && territoryTileIds.Contains(row.CampaignMapId))
            .OrderBy(row => row.ExpansionOrder);

        return Number(settlementTileId, OwnTileStatus(settlementTileId, stored), picks.Select(row => (row.CampaignMapId, row.Status)));
    }

    /// <summary>
    /// The rows to store for the tiles the player asked for, in their order after the Settlement's own tile, or every reason the list is refused.
    /// </summary>
    /// <remarks>A tile already stored keeps its status wherever it moves to; a new one is planned.</remarks>
    public static ServiceResult<IReadOnlyList<ExpansionTileRow>> Replace(
        int settlementTileId,
        IReadOnlyList<ExpansionTileRequest> requested,
        IReadOnlyCollection<ExpansionTileRow> stored,
        IReadOnlySet<int> territoryTileIds)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(territoryTileIds);

        var errors = new List<string>();
        var seen = new HashSet<int>();

        foreach (ExpansionTileRequest tile in requested)
        {
            if (tile.CampaignMapId is not int tileId)
            {
                errors.Add($"Tile ({tile.X}, {tile.Y}) is not on the map.");
            }
            else if (tileId == settlementTileId)
            {
                errors.Add($"Tile ({tile.X}, {tile.Y}) is the settlement's own tile, which is always first.");
            }
            else if (territoryTileIds.Contains(tileId) == false)
            {
                errors.Add($"Tile ({tile.X}, {tile.Y}) is not part of this settlement's territory.");
            }
            else if (seen.Add(tileId) == false)
            {
                errors.Add($"Tile ({tile.X}, {tile.Y}) appears more than once.");
            }
        }

        if (errors.Count > 0)
        {
            return ServiceResult<IReadOnlyList<ExpansionTileRow>>.Fail(errors);
        }

        Dictionary<int, SettlementExpansionStatus> statusByTileId = stored.ToDictionary(row => row.CampaignMapId, row => row.Status);

        IEnumerable<(int, SettlementExpansionStatus)> picks = requested
            .Select(tile => tile.CampaignMapId!.Value)
            .Select(tileId => (tileId, statusByTileId.GetValueOrDefault(tileId, SettlementExpansionStatus.Planned)));

        return ServiceResult<IReadOnlyList<ExpansionTileRow>>.Succeed(Number(settlementTileId, OwnTileStatus(settlementTileId, stored), picks));
    }

    /// <summary>
    /// The own tile's status as the last harvest staffed it, or Harvested where no row is stored yet, since a Settlement works its own tile first.
    /// </summary>
    private static SettlementExpansionStatus OwnTileStatus(int settlementTileId, IReadOnlyCollection<ExpansionTileRow> stored)
    {
        return stored.FirstOrDefault(row => row.CampaignMapId == settlementTileId)?.Status ?? SettlementExpansionStatus.Harvested;
    }

    private static List<ExpansionTileRow> Number(
        int settlementTileId,
        SettlementExpansionStatus ownTileStatus,
        IEnumerable<(int CampaignMapId, SettlementExpansionStatus Status)> picks)
    {
        return
        [
            new ExpansionTileRow(settlementTileId, 1, ownTileStatus),
            .. picks.Select((pick, index) => new ExpansionTileRow(pick.CampaignMapId, index + 2, pick.Status)),
        ];
    }
}
