using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// One tile of a Settlement's expansion order as the allocator sees it: the workers it takes to work fully, and whether it can be worked this Round at all.
/// </summary>
/// <param name="IsWorkable">False for a tile that is occupied or disputed, which keeps its place in the order but takes nobody.</param>
internal readonly record struct LabourTile(int CampaignMapId, int Requirement, bool IsWorkable);

/// <summary>
/// A territory tile the player has neither chosen nor excluded, which the allocator may append to the order, with what it would give when fully worked.
/// </summary>
/// <param name="FoodRations">The tile's full food yield priced in rations through the people's Food set.</param>
/// <param name="Materials">The tile's full material yield, every material summed.</param>
internal readonly record struct CandidateTile(int CampaignMapId, int Requirement, ScaledAmount FoodRations, ScaledAmount Materials);

/// <summary>
/// The workers placed on one tile.
/// </summary>
/// <param name="IsAutoSelected">True for a tile the allocator appended to the order, which the caller writes as a new expansion row.</param>
internal readonly record struct StaffedTile(int CampaignMapId, long Workers, int Requirement, bool IsAutoSelected)
{
    /// <summary>
    /// What the staffing means for the tile's expansion row.
    /// </summary>
    public SettlementExpansionStatus Status => Workers <= 0
        ? SettlementExpansionStatus.Planned
        : Workers < Requirement ? SettlementExpansionStatus.PartiallyHarvested : SettlementExpansionStatus.Harvested;
}

/// <summary>
/// Where a Settlement's workers went: every tile of the order, then every tile appended to it, and those left with nothing to work.
/// </summary>
internal sealed record WorkAllocation(IReadOnlyList<StaffedTile> Tiles, long SpareWorkers);

/// <summary>
/// Places a Settlement's workers on its territory tiles.
/// </summary>
/// <remarks>
/// <para>
/// <b>Workers fill tiles in expansion order.</b> Each tile takes up to its labour requirement before the next gets any, so the player's first picks are worked
/// first. A tile that cannot be worked this Round takes nobody and the workers pass on to the next.
/// </para>
/// <para>
/// <b>Auto-selection.</b> Workers left once every tile of the order is full go to the best candidate, then the next best, until they are placed or the territory runs
/// out. Best is the most food per worker in rations, then materials per worker, then the lowest tile id (<see cref="RankCandidates"/>). Whatever is still left is spare.
/// </para>
/// <para>
/// See "Labour" in <c>docs/design/settlements.md</c>.
/// </para>
/// </remarks>
internal static class SettlementWorkAllocation
{
    /// <summary>
    /// Compares two amounts per worker by cross-multiplying, since dividing would round and make false ties.
    /// </summary>
    private static readonly Comparer<(ScaledAmount Amount, int Workers)> _PER_WORKER = Comparer<(ScaledAmount Amount, int Workers)>.Create(
        (left, right) => ((Int128)left.Amount.RawValue * right.Workers).CompareTo((Int128)right.Amount.RawValue * left.Workers));

    /// <param name="workforce">The Settlement's effective labour. Nothing, or less, places nobody.</param>
    /// <param name="order">The Settlement's own tile, then the player's tiles in their order.</param>
    /// <param name="candidates">The workable territory tiles neither in the order nor Excluded, best first (<see cref="RankCandidates"/>).</param>
    public static WorkAllocation Allocate(long workforce, IReadOnlyList<LabourTile> order, IReadOnlyList<CandidateTile> candidates)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(candidates);

        long remaining = workforce < 0 ? 0 : workforce;
        var tiles = new List<StaffedTile>(order.Count);

        foreach (LabourTile tile in order)
        {
            long workers = tile.IsWorkable ? Math.Min(remaining, tile.Requirement) : 0;

            remaining -= workers;
            tiles.Add(new StaffedTile(tile.CampaignMapId, workers, tile.Requirement, IsAutoSelected: false));
        }

        foreach (CandidateTile candidate in candidates)
        {
            if (remaining <= 0)
            {
                break;
            }

            long workers = Math.Min(remaining, candidate.Requirement);

            remaining -= workers;
            tiles.Add(new StaffedTile(candidate.CampaignMapId, workers, candidate.Requirement, IsAutoSelected: true));
        }

        return new WorkAllocation(tiles, remaining);
    }

    /// <summary>
    /// The candidates best first: the most food per worker, then the most materials per worker, then the lowest tile id.
    /// </summary>
    public static IReadOnlyList<CandidateTile> RankCandidates(IEnumerable<CandidateTile> candidates)
    {
        return
        [
            .. candidates
                .OrderByDescending(candidate => (candidate.FoodRations, candidate.Requirement), _PER_WORKER)
                .ThenByDescending(candidate => (candidate.Materials, candidate.Requirement), _PER_WORKER)
                .ThenBy(candidate => candidate.CampaignMapId)
        ];
    }
}
