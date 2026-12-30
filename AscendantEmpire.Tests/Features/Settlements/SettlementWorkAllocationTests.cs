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

    [Test, Description("Pins that tiles rank by exact yield per worker: a tile's size alone never ranks it, equal ratios fall to the lower id, and one thousandth more or less decides.")]
    public void ShouldRankByExactYieldPerWorker([Values] bool isFood, [Values(1, 3, 7, 1_000_000)] int scale)
    {
        const long YIELD_RAW = 50_001;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(RankAgainstScaled(scaledTileId: 2, extraRaw: 0), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(RankAgainstScaled(scaledTileId: 0, extraRaw: 0), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(RankAgainstScaled(scaledTileId: 2, extraRaw: 1), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(RankAgainstScaled(scaledTileId: 0, extraRaw: -1), Is.EqualTo(new[] { 1, 0 }));
        }

        int[] RankAgainstScaled(int scaledTileId, long extraRaw)
        {
            CandidateTile[] candidates = [Build(1, _REQUIREMENT, YIELD_RAW), Build(scaledTileId, _REQUIREMENT * scale, (YIELD_RAW * scale) + extraRaw)];

            return [.. SettlementWorkAllocation.RankCandidates(candidates).Select(candidate => candidate.CampaignMapId)];
        }

        CandidateTile Build(int tileId, int requirement, long yieldRaw)
        {
            ScaledAmount yieldAmount = ScaledAmount.FromRaw(yieldRaw);

            return new CandidateTile(tileId, requirement, isFood ? yieldAmount : ScaledAmount.Zero, isFood ? ScaledAmount.Zero : yieldAmount);
        }
    }

    [Test, Description("Pins that materials only break a tie on food: the least extra food per worker outranks any amount of materials.")]
    public void ShouldRankFoodAboveAnyMaterials([Values(0, 1, 1_000_000)] int materials)
    {
        CandidateTile[] candidates =
        [
            new(1, _REQUIREMENT, ScaledAmount.FromRaw(10_000), ScaledAmount.FromWhole(materials)),
            new(2, _REQUIREMENT, ScaledAmount.FromRaw(10_001), ScaledAmount.Zero),
        ];

        Assert.That(SettlementWorkAllocation.RankCandidates(candidates).Select(candidate => candidate.CampaignMapId), Is.EqualTo(new[] { 2, 1 }));
    }

    private static CandidateTile Candidate(int tileId, int food) => new(tileId, _REQUIREMENT, ScaledAmount.FromWhole(food), ScaledAmount.Zero);
}
