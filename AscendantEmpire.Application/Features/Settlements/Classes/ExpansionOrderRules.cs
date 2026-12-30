using AscendantEmpire.Domain.Enums.Settlements;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>One tile of a Settlement's expansion order. An Excluded tile has no number.</summary>
internal sealed record ExpansionTileRow(
    int CampaignMapId,
    int? ExpansionOrder,
    SettlementExpansionStatus Status,
    SettlementTileSelection Selection = SettlementTileSelection.Player);

/// <summary>One tile the player asked for, by world coordinate, with the tile id it resolves to, or <see langword="null"/> where it is off the map.</summary>
internal readonly record struct ExpansionTileRequest(int X, int Y, int? CampaignMapId);

/// <summary>
/// The rules of a Settlement's expansion order: how a stored order reads against the territory as it stands, and what a replacement may write.
/// </summary>
/// <remarks>
/// <para>
/// <b>The Settlement's own tile is always 1, and always the player's.</b> It is written on completion, but a Settlement completed before the order existed has no row, so
/// the read puts it first whatever is stored, as Harvested until a harvest writes its row.
/// </para>
/// <para>
/// <b>The player's tiles come first, then the game's.</b> Excluded tiles follow with no number.
/// </para>
/// <para>
/// <b>Ownership is read, never implied.</b> A stored tile the Settlement no longer owns is left out and the numbers closed up, rather than every ownership write having to
/// remember the order. The next save rewrites the list without it.
/// </para>
/// </remarks>
internal static class ExpansionOrderRules
{
    /// <summary>
    /// The order as the player sees it: the Settlement's own tile as 1, each stored tile still in its territory renumbered from 2, then the Excluded tiles.
    /// </summary>
    public static IReadOnlyList<ExpansionTileRow> Read(int settlementTileId, IReadOnlyCollection<ExpansionTileRow> stored, IReadOnlySet<int> territoryTileIds)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(territoryTileIds);

        ExpansionTileRow[] held = [.. stored.Where(row => row.CampaignMapId != settlementTileId && territoryTileIds.Contains(row.CampaignMapId))];

        IEnumerable<ExpansionTileRow> worked = held
            .Where(row => row.Selection != SettlementTileSelection.Excluded)
            .OrderBy(row => row.Selection)
            .ThenBy(row => row.ExpansionOrder);

        IEnumerable<ExpansionTileRow> excluded = held.Where(row => row.Selection == SettlementTileSelection.Excluded);

        return Number(OwnTile(settlementTileId, stored), worked, excluded);
    }

    /// <summary>
    /// The rows to store for the player's tiles, in their order after the Settlement's own tile, and the tiles they excluded, or every reason the lists are refused.
    /// </summary>
    /// <remarks>
    /// <para>A tile already stored keeps its status wherever it moves to; a new or excluded one is planned.</para>
    /// <para>
    /// A stored tile named in neither list is left to the game. One the game chose stays, one the player chose becomes the game's after those, and an Excluded one is
    /// dropped. The next harvest picks the game's tiles again on merit, so all of them last only until then.
    /// </para>
    /// </remarks>
    public static ServiceResult<IReadOnlyList<ExpansionTileRow>> Replace(
        int settlementTileId,
        IReadOnlyList<ExpansionTileRequest> requested,
        IReadOnlyList<ExpansionTileRequest> excluded,
        IReadOnlyCollection<ExpansionTileRow> stored,
        IReadOnlySet<int> territoryTileIds)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(excluded);
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(territoryTileIds);

        var errors = new List<string>();

        HashSet<int> requestedIds = CheckTiles(requested, settlementTileId, territoryTileIds, "is the settlement's own tile, which is always first.", errors);
        HashSet<int> excludedIds = CheckTiles(excluded, settlementTileId, territoryTileIds, "is the settlement's own tile, which cannot be excluded.", errors);

        errors.AddRange(excluded
            .Where(tile => tile.CampaignMapId is int tileId && requestedIds.Contains(tileId))
            .Select(tile => $"Tile ({tile.X}, {tile.Y}) cannot be both worked and excluded.")
            .Distinct());

        if (errors.Count > 0)
        {
            return ServiceResult<IReadOnlyList<ExpansionTileRow>>.Fail(errors);
        }

        Dictionary<int, SettlementExpansionStatus> statusByTileId = stored.ToDictionary(row => row.CampaignMapId, row => row.Status);

        IEnumerable<ExpansionTileRow> playerRows = requested
            .Select(tile => tile.CampaignMapId!.Value)
            .Select(tileId => new ExpansionTileRow(tileId, null, statusByTileId.GetValueOrDefault(tileId, SettlementExpansionStatus.Planned)));

        IEnumerable<ExpansionTileRow> autoRows = stored
            .Where(row => row.Selection != SettlementTileSelection.Excluded && row.CampaignMapId != settlementTileId)
            .Where(row => territoryTileIds.Contains(row.CampaignMapId))
            .Where(row => requestedIds.Contains(row.CampaignMapId) == false && excludedIds.Contains(row.CampaignMapId) == false)
            .OrderBy(row => row.Selection == SettlementTileSelection.Player)
            .ThenBy(row => row.ExpansionOrder)
            .Select(row => row with { Selection = SettlementTileSelection.Auto });

        IEnumerable<ExpansionTileRow> excludedRows = excluded
            .Select(tile => new ExpansionTileRow(tile.CampaignMapId!.Value, null, SettlementExpansionStatus.Planned, SettlementTileSelection.Excluded));

        return ServiceResult<IReadOnlyList<ExpansionTileRow>>.Succeed(Number(OwnTile(settlementTileId, stored), playerRows.Concat(autoRows), excludedRows));
    }

    /// <summary>Adds every reason a tile of the list is refused to <paramref name="errors"/>, and returns the tiles that were not.</summary>
    private static HashSet<int> CheckTiles(
        IReadOnlyList<ExpansionTileRequest> tiles,
        int settlementTileId,
        IReadOnlySet<int> territoryTileIds,
        string ownTileError,
        List<string> errors)
    {
        var seen = new HashSet<int>();

        foreach (ExpansionTileRequest tile in tiles)
        {
            if (tile.CampaignMapId is not int tileId)
            {
                errors.Add($"Tile ({tile.X}, {tile.Y}) is not on the map.");
            }
            else if (tileId == settlementTileId)
            {
                errors.Add($"Tile ({tile.X}, {tile.Y}) {ownTileError}");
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

        return seen;
    }

    /// <summary>
    /// The own tile with the status the last harvest gave it, or Harvested where no row is stored yet, since a Settlement works its own tile first.
    /// </summary>
    private static ExpansionTileRow OwnTile(int settlementTileId, IReadOnlyCollection<ExpansionTileRow> stored)
    {
        SettlementExpansionStatus status = stored.FirstOrDefault(row => row.CampaignMapId == settlementTileId)?.Status ?? SettlementExpansionStatus.Harvested;

        return new ExpansionTileRow(settlementTileId, 1, status);
    }

    private static List<ExpansionTileRow> Number(ExpansionTileRow ownTile, IEnumerable<ExpansionTileRow> worked, IEnumerable<ExpansionTileRow> excluded)
    {
        return
        [
            ownTile,
            .. worked.Select((row, index) => row with { ExpansionOrder = index + 2 }),
            .. excluded.OrderBy(row => row.CampaignMapId).Select(row => row with { ExpansionOrder = null }),
        ];
    }
}
