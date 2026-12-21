using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Domain.Enums.Settlements;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="ExpansionOrderRules"/>: how a stored order reads back against the territory as it stands, and what a replacement may write.
/// </summary>
[TestFixture]
internal class ExpansionOrderRulesTests
{
    private const int _OWN_TILE_ID = 10;

    [Test, Description("A settlement with nothing stored still opens its order with its own tile, harvested, because that row is only written on completion.")]
    public void ShouldPutTheSettlementTileFirstWhenNothingIsStored()
    {
        IReadOnlyList<ExpansionTileRow> order = ExpansionOrderRules.Read(_OWN_TILE_ID, [], new HashSet<int> { _OWN_TILE_ID });

        Assert.That(order, Is.EqualTo(new[] { new ExpansionTileRow(_OWN_TILE_ID, 1, SettlementExpansionStatus.Harvested) }));
    }

    [Test, Description("The own tile reads with the status the last harvest stored for it, so a settlement too sick to work shows its own tile as Planned.")]
    public void ShouldReadTheSettlementTilesStoredStatusWhenItHasARow()
    {
        ExpansionTileRow[] stored = [new(_OWN_TILE_ID, 1, SettlementExpansionStatus.Planned)];

        IReadOnlyList<ExpansionTileRow> order = ExpansionOrderRules.Read(_OWN_TILE_ID, stored, new HashSet<int> { _OWN_TILE_ID });

        Assert.That(order.Single().Status, Is.EqualTo(SettlementExpansionStatus.Planned));
    }

    [Test, Description("A tile the settlement has since lost drops out and the numbers close up, so the order never shows a gap or a tile it does not own.")]
    public void ShouldCloseUpTheNumbersWhenAStoredTileLeftTheTerritory()
    {
        ExpansionTileRow[] stored =
        [
            new(_OWN_TILE_ID, 1, SettlementExpansionStatus.Harvested),
            new(11, 2, SettlementExpansionStatus.Planned),
            new(12, 3, SettlementExpansionStatus.Planned),
            new(13, 4, SettlementExpansionStatus.Planned),
        ];

        IReadOnlyList<ExpansionTileRow> order = ExpansionOrderRules.Read(_OWN_TILE_ID, stored, new HashSet<int> { _OWN_TILE_ID, 11, 13 });

        Assert.That(order, Is.EqualTo(new[]
        {
            new ExpansionTileRow(_OWN_TILE_ID, 1, SettlementExpansionStatus.Harvested),
            new ExpansionTileRow(11, 2, SettlementExpansionStatus.Planned),
            new ExpansionTileRow(13, 3, SettlementExpansionStatus.Planned),
        }));
    }

    [Test, Description("A stored row claiming the own tile at a later number is ignored on read, because the own tile is always 1 and must never appear twice.")]
    public void ShouldNotRepeatTheSettlementTileWhenItIsStoredOutOfPlace()
    {
        ExpansionTileRow[] stored = [new(11, 1, SettlementExpansionStatus.Planned), new(_OWN_TILE_ID, 2, SettlementExpansionStatus.Harvested)];

        IReadOnlyList<ExpansionTileRow> order = ExpansionOrderRules.Read(_OWN_TILE_ID, stored, new HashSet<int> { _OWN_TILE_ID, 11 });

        Assert.That(order.Select(row => row.CampaignMapId), Is.EqualTo(new[] { _OWN_TILE_ID, 11 }));
    }

    [Test, Description("Moving a harvested tile in the order keeps it harvested, because reordering a plan must not undo expansion that has already happened.")]
    public void ShouldKeepAHarvestedTilesStatusWhenItIsMovedInTheOrder()
    {
        ExpansionTileRow[] stored = [new(11, 2, SettlementExpansionStatus.Harvested), new(12, 3, SettlementExpansionStatus.Planned)];

        IReadOnlyList<ExpansionTileRow> rows = Replace(stored, Request(12), Request(11)).SuccessValue!;

        Assert.That(rows, Is.EqualTo(new[]
        {
            new ExpansionTileRow(_OWN_TILE_ID, 1, SettlementExpansionStatus.Harvested),
            new ExpansionTileRow(12, 2, SettlementExpansionStatus.Planned),
            new ExpansionTileRow(11, 3, SettlementExpansionStatus.Harvested),
        }));
    }

    [Test, Description("A tile picked for the first time is planned, because nothing has expanded into it yet.")]
    public void ShouldMarkANewlyPickedTilePlanned()
    {
        IReadOnlyList<ExpansionTileRow> rows = Replace([], Request(11)).SuccessValue!;

        Assert.That(rows[1], Is.EqualTo(new ExpansionTileRow(11, 2, SettlementExpansionStatus.Planned)));
    }

    [Test, Description("An empty list is a valid plan, the settlement's own tile alone, which is how a player clears every pick.")]
    public void ShouldAcceptAnEmptyListAsTheSettlementTileAlone()
    {
        IReadOnlyList<ExpansionTileRow> rows = Replace([]).SuccessValue!;

        Assert.That(rows, Is.EqualTo(new[] { new ExpansionTileRow(_OWN_TILE_ID, 1, SettlementExpansionStatus.Harvested) }));
    }

    [Test, Description("The settlement's own tile is always 1, so sending it in the list is refused rather than letting it move.")]
    public void ShouldRefuseTheSettlementTileWhenItIsSentInTheList()
    {
        ServiceResult<IReadOnlyList<ExpansionTileRow>> result = Replace([], Request(_OWN_TILE_ID, x: 4, y: 5));

        Assert.That(result.Errors, Has.Some.EqualTo("Tile (4, 5) is the settlement's own tile, which is always first."));
    }

    [Test, Description("Only the settlement's territory can be ordered, so a tile outside it is refused by its coordinate.")]
    public void ShouldRefuseATileOutsideTheTerritory()
    {
        ServiceResult<IReadOnlyList<ExpansionTileRow>> result = Replace([], Request(99, x: 7, y: 2));

        Assert.That(result.Errors, Has.Some.EqualTo("Tile (7, 2) is not part of this settlement's territory."));
    }

    [Test, Description("A coordinate off the map is refused by its coordinate rather than failing the request, because it is the client's mistake.")]
    public void ShouldRefuseACoordinateOffTheMap()
    {
        ServiceResult<IReadOnlyList<ExpansionTileRow>> result = Replace([], new ExpansionTileRequest(-1, 40, null));

        Assert.That(result.Errors, Has.Some.EqualTo("Tile (-1, 40) is not on the map."));
    }

    [Test, Description("A tile can hold only one number, so a list naming it twice is refused.")]
    public void ShouldRefuseADuplicateTile()
    {
        ServiceResult<IReadOnlyList<ExpansionTileRow>> result = Replace([], Request(11, x: 1, y: 1), Request(11, x: 1, y: 1));

        Assert.That(result.Errors, Has.Some.EqualTo("Tile (1, 1) appears more than once."));
    }

    [Test, Description("Every bad tile is named at once, so the player can fix the whole list in one go.")]
    public void ShouldReportEveryBadTileWhenSeveralAreRefused()
    {
        ServiceResult<IReadOnlyList<ExpansionTileRow>> result = Replace([], Request(99, x: 7, y: 2), new ExpansionTileRequest(-1, 40, null));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors.Count(), Is.EqualTo(2));
        }
    }

    private static ServiceResult<IReadOnlyList<ExpansionTileRow>> Replace(IReadOnlyCollection<ExpansionTileRow> stored, params ExpansionTileRequest[] requested)
    {
        return ExpansionOrderRules.Replace(_OWN_TILE_ID, requested, stored, new HashSet<int> { _OWN_TILE_ID, 11, 12, 13 });
    }

    private static ExpansionTileRequest Request(int campaignMapId, int x = 0, int y = 0)
    {
        return new ExpansionTileRequest(x, y, campaignMapId);
    }
}
