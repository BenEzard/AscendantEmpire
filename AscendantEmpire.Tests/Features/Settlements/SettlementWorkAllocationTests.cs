using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="SettlementWorkAllocation"/>: how a Settlement's workers are placed along its expansion order and onto the tiles it picks for itself.
/// </summary>
/// <remarks>No database - the allocator is pure. Each ordered tile needs 40 workers unless a test says otherwise.</remarks>
[TestFixture]
internal class SettlementWorkAllocationTests
{
    private const int _REQUIREMENT = 40;

    private static readonly LabourTile[] _ORDER = [new(1, _REQUIREMENT, IsWorkable: true), new(2, _REQUIREMENT, IsWorkable: true), new(3, _REQUIREMENT, IsWorkable: true)];

    [Test, Description("Pins that workers fill tiles in expansion order, each up to its requirement before the next gets any, so 100 workers give 40, 40 and 20.")]
    public void ShouldFillEachTileBeforeTheNextWhenWorkersRunShort()
    {
        WorkAllocation allocation = SettlementWorkAllocation.Allocate(100, _ORDER, []);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Tiles.Select(tile => tile.Workers), Is.EqualTo(new long[] { 40, 40, 20 }));
            Assert.That(allocation.SpareWorkers, Is.Zero);
        }
    }

    [Test, Description("Pins the status each staffing earns: full is Harvested, short is Partially Harvested, and nobody is Planned.")]
    public void ShouldGiveEachTileTheStatusItsStaffingEarns()
    {
        WorkAllocation allocation = SettlementWorkAllocation.Allocate(60, _ORDER, []);

        Assert.That(
            allocation.Tiles.Select(tile => tile.Status),
            Is.EqualTo(new[] { SettlementExpansionStatus.Harvested, SettlementExpansionStatus.PartiallyHarvested, SettlementExpansionStatus.Planned }));
    }

    [Test, Description("Pins that a tile that cannot be worked keeps its place but takes nobody, and its workers pass on to the next tile.")]
    public void ShouldPassOverATileWhenItCannotBeWorked()
    {
        LabourTile[] order = [new(1, _REQUIREMENT, IsWorkable: true), new(2, _REQUIREMENT, IsWorkable: false), new(3, _REQUIREMENT, IsWorkable: true)];

        WorkAllocation allocation = SettlementWorkAllocation.Allocate(80, order, []);

        Assert.That(allocation.Tiles.Select(tile => tile.Workers), Is.EqualTo(new long[] { 40, 0, 40 }));
    }

    [Test, Description("Pins that workers left once the order is full go to the candidates in the order given, and only as many as are needed are appended.")]
    public void ShouldAppendCandidatesWhenTheOrderIsFull()
    {
        CandidateTile[] candidates = [Candidate(7, food: 50), Candidate(8, food: 10), Candidate(9, food: 5)];

        WorkAllocation allocation = SettlementWorkAllocation.Allocate(150, _ORDER, candidates);

        StaffedTile[] appended = [.. allocation.Tiles.Where(tile => tile.IsAutoSelected)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(appended.Select(tile => tile.CampaignMapId), Is.EqualTo(new[] { 7 }));
            Assert.That(appended.Single().Workers, Is.EqualTo(30));
            Assert.That(appended.Single().Status, Is.EqualTo(SettlementExpansionStatus.PartiallyHarvested));
        }
    }

    [Test, Description("Pins that workers left once the order and every candidate are full are reported as spare rather than lost.")]
    public void ShouldReportSpareWorkersWhenTheTerritoryRunsOut()
    {
        WorkAllocation allocation = SettlementWorkAllocation.Allocate(200, _ORDER, [Candidate(7, food: 50)]);

        Assert.That(allocation.SpareWorkers, Is.EqualTo(200 - (4 * _REQUIREMENT)));
    }

    [Test, Description("Pins that no candidate is appended while the order still has room, since the player's picks come first.")]
    public void ShouldAppendNothingWhenTheOrderAbsorbsEveryWorker()
    {
        WorkAllocation allocation = SettlementWorkAllocation.Allocate(120, _ORDER, [Candidate(7, food: 50)]);

        Assert.That(allocation.Tiles.Any(tile => tile.IsAutoSelected), Is.False);
    }

    [TestCase(0, Description = "Pins that a Settlement with nobody healthy places nobody.")]
    [TestCase(-5, Description = "Pins that a negative workforce, which only corrupt data could give, places nobody rather than a negative crew.")]
    public void ShouldPlaceNobodyWhenThereIsNoWorkforce(long workforce)
    {
        WorkAllocation allocation = SettlementWorkAllocation.Allocate(workforce, _ORDER, [Candidate(7, food: 50)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Tiles.Select(tile => tile.Workers), Is.All.Zero);
            Assert.That(allocation.Tiles.Any(tile => tile.IsAutoSelected), Is.False);
            Assert.That(allocation.SpareWorkers, Is.Zero);
        }
    }

    [Test, Description("Pins the auto-selection ranking: the most food first, then the most materials, then the lowest tile id.")]
    public void ShouldRankByFoodThenMaterialsThenTileId()
    {
        CandidateTile[] candidates =
        [
            Candidate(5, food: 10, materials: 0),
            Candidate(4, food: 10, materials: 8),
            Candidate(3, food: 20, materials: 0),
            Candidate(2, food: 10, materials: 8),
        ];

        IReadOnlyList<CandidateTile> ranked = SettlementWorkAllocation.RankCandidates(candidates);

        Assert.That(ranked.Select(candidate => candidate.CampaignMapId), Is.EqualTo(new[] { 3, 2, 4, 5 }));
    }

    private static CandidateTile Candidate(int tileId, int food, int materials = 0) =>
        new(tileId, _REQUIREMENT, ScaledAmount.FromWhole(food), ScaledAmount.FromWhole(materials));
}
