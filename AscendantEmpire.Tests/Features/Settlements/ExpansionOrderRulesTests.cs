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
    private const int _OUTSIDE_TILE_ID = 99;

    private static readonly HashSet<int> _TERRITORY = [_OWN_TILE_ID, 11, 12, 13];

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

    [Test, Description("Whatever mix is stored, the player's tiles read before the game's and Excluded ones last, numbered without a gap and each group in its stored order.")]
    public void ShouldReadEveryMixOfSelectionsInWorkingOrder([Values] SettlementTileSelection first, [Values] SettlementTileSelection second, [Values] SettlementTileSelection third)
    {
        // Ids fall as the numbers rise, so an order taken from ids would show.
        ExpansionTileRow[] stored = [StoredRow(13, 2, first), StoredRow(12, 3, second), StoredRow(11, 4, third)];

        IReadOnlyList<ExpansionTileRow> order = ExpansionOrderRules.Read(_OWN_TILE_ID, stored, _TERRITORY);

        ExpansionTileRow[] worked = [.. order.Where(row => row.Selection != SettlementTileSelection.Excluded)];
        Dictionary<int, SettlementTileSelection> selectionByTileId = stored.ToDictionary(row => row.CampaignMapId, row => row.Selection);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(order[0].CampaignMapId, Is.EqualTo(_OWN_TILE_ID));
            Assert.That(order.Skip(1).ToDictionary(row => row.CampaignMapId, row => row.Selection), Is.EquivalentTo(selectionByTileId));
            Assert.That(order.Select(row => row.Selection), Is.Ordered);
            Assert.That(worked.Select(row => row.ExpansionOrder), Is.EqualTo(Enumerable.Range(1, worked.Length)));
            Assert.That(order.Except(worked).Select(row => row.ExpansionOrder), Is.All.Null);

            foreach (IGrouping<SettlementTileSelection, ExpansionTileRow> group in worked.Skip(1).GroupBy(row => row.Selection))
            {
                Assert.That(group.Select(row => row.CampaignMapId), Is.Ordered.Descending);
            }
        }
    }

    [Test, Description("A tile named in a list takes that list's selection whatever it was; one left out goes to the game, keeping its row only if it was being worked.")]
    public void ShouldDecideATilesSelectionFromWhatItWasAndWhichListNamesIt(
        [Values(null, SettlementTileSelection.Player, SettlementTileSelection.Auto, SettlementTileSelection.Excluded)] SettlementTileSelection? before,
        [Values(null, SettlementTileSelection.Player, SettlementTileSelection.Excluded)] SettlementTileSelection? namedAs)
    {
        ExpansionTileRow[] stored = before is SettlementTileSelection selection ? [StoredRow(11, 2, selection)] : [];
        ExpansionTileRequest[] requested = namedAs == SettlementTileSelection.Player ? [Request(11)] : [];
        ExpansionTileRequest[] excluded = namedAs == SettlementTileSelection.Excluded ? [Request(11)] : [];

        IReadOnlyList<ExpansionTileRow> rows = ReplaceExcluding(stored, requested, excluded).SuccessValue!;

        bool wasWorked = before is SettlementTileSelection.Player or SettlementTileSelection.Auto;
        SettlementTileSelection? expected = namedAs ?? (wasWorked ? SettlementTileSelection.Auto : null);
        ExpansionTileRow? row = rows.SingleOrDefault(candidate => candidate.CampaignMapId == 11);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(row?.Selection, Is.EqualTo(expected));
            Assert.That(row?.ExpansionOrder is null, Is.EqualTo(expected is null or SettlementTileSelection.Excluded), "Only a worked tile holds a number.");

            if (row is not null)
            {
                bool keepsStatus = wasWorked && expected != SettlementTileSelection.Excluded;
                Assert.That(row.Status, Is.EqualTo(keepsStatus ? SettlementExpansionStatus.Harvested : SettlementExpansionStatus.Planned));
            }
        }
    }

    [Test, Description("Tiles handed back to the game queue behind the ones it already had, so giving one up never displaces ground the game chose.")]
    public void ShouldQueueHandedBackTilesBehindTheGamesOwn()
    {
        ExpansionTileRow[] stored = [StoredRow(11, 2, SettlementTileSelection.Player), StoredRow(12, 3, SettlementTileSelection.Player), StoredRow(13, 4, SettlementTileSelection.Auto)];

        IReadOnlyList<ExpansionTileRow> rows = Replace(stored).SuccessValue!;

        Assert.That(rows.Skip(1).Select(row => row.CampaignMapId), Is.EqualTo(new[] { 13, 11, 12 }));
    }

    [Test, Description("Both lists are held to the same checks, so no bad tile can be saved by sending it as Excluded instead.")]
    public void ShouldRefuseTheSameTilesInEitherList([Values] bool isExcluded, [Values(null, _OWN_TILE_ID, _OUTSIDE_TILE_ID)] int? badTileId)
    {
        ExpansionTileRequest[] bad = [new(7, 2, badTileId)];

        ServiceResult<IReadOnlyList<ExpansionTileRow>> result = isExcluded ? ReplaceExcluding([], [], bad) : ReplaceExcluding([], bad, []);

        Assert.That(result.Errors, Has.Exactly(1).Contains("(7, 2)"));
    }

    [TestCase(2, 0, Description = "A tile can hold only one number, so the player's list may name it once.")]
    [TestCase(0, 2, Description = "The excluded list may name a tile once too, since it can hold only one row.")]
    [TestCase(1, 1, Description = "A tile cannot be both kept and barred, so only one of the lists may name it.")]
    public void ShouldRefuseATileNamedMoreThanOnce(int timesRequested, int timesExcluded)
    {
        ExpansionTileRequest[] requested = [.. Enumerable.Repeat(Request(11, x: 1, y: 1), timesRequested)];
        ExpansionTileRequest[] excluded = [.. Enumerable.Repeat(Request(11, x: 1, y: 1), timesExcluded)];

        Assert.That(ReplaceExcluding([], requested, excluded).Errors, Has.Exactly(1).Contains("(1, 1)"));
    }

    /// <summary>A stored row as the harvest leaves it: worked unless Excluded, which holds no number.</summary>
    private static ExpansionTileRow StoredRow(int tileId, int order, SettlementTileSelection selection)
    {
        return selection == SettlementTileSelection.Excluded
            ? new ExpansionTileRow(tileId, null, SettlementExpansionStatus.Planned, selection)
            : new ExpansionTileRow(tileId, order, SettlementExpansionStatus.Harvested, selection);
    }

    private static ServiceResult<IReadOnlyList<ExpansionTileRow>> Replace(IReadOnlyCollection<ExpansionTileRow> stored, params ExpansionTileRequest[] requested)
    {
        return ReplaceExcluding(stored, requested, []);
    }

    private static ServiceResult<IReadOnlyList<ExpansionTileRow>> ReplaceExcluding(
        IReadOnlyCollection<ExpansionTileRow> stored,
        ExpansionTileRequest[] requested,
        ExpansionTileRequest[] excluded)
    {
        return ExpansionOrderRules.Replace(_OWN_TILE_ID, requested, excluded, stored, _TERRITORY);
    }

    private static ExpansionTileRequest Request(int campaignMapId, int x = 0, int y = 0)
    {
        return new ExpansionTileRequest(x, y, campaignMapId);
    }
}
