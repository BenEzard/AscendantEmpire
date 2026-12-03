using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Technologies.Handlers;
using AscendantEmpire.BackendContracts.Technologies;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Pins what the technology upsert does when a catalogue edit re-numbers the era, which only a real unique index can judge.
/// </summary>
/// <remarks>
/// <para>
/// Containerised rather than in-memory, and the tier is forced by the thing under test: SortOrder is positional, so one entry added or dropped re-numbers every
/// entry after it, and <c>UX_Technology_Era_SortOrder</c> is checked per statement. The in-memory provider reproduces neither the index nor the statement-level
/// check, so a re-order passes there whatever order the updates go out in.
/// </para>
/// <para>
/// What went wrong in the field, and what this stops coming back: <c>Hunting</c> was dropped from the catalogue but not from the database, and the re-seed was
/// refused at (Stone, 150) because the row moving onto that slot found the stale one still holding it. A technology the request omits is never re-ordered, so
/// no ordering can rescue that - which is why the last test pins the failure as loud and whole rather than half-applied.
/// </para>
/// <para>
/// The companion in-memory fixture, <see cref="UpsertTechnologiesHandlerTests"/>, keeps everything the handler decides for itself - derivation within an era,
/// the child collections, the cycle check, and refusing two entries that claim one slot.
/// </para>
/// </remarks>
[TestFixture]
internal class UpsertTechnologiesSortOrderTests : SqlServerTestBase
{
    /// <summary>
    /// How many entries the both-directions test authors before editing the catalogue.
    /// </summary>
    /// <remarks>
    /// Enough to hold a block moving down and a block moving up on either side of the edit, so the assertion covers a shift in each direction rather than one.
    /// </remarks>
    private const int _FIELD_SHAPE_ENTRY_COUNT = 40;

    #region Re-ordering

    [Test, Description("An entry slotted into the middle of an era moves every later entry down one, which is the catalogue edit that broke the re-seed.")]
    public async Task ShouldRenumberTheEraWhenAnEntryIsInsertedInTheMiddleAsync()
    {
        await UpsertAsync(Catalogue("Alpha", "Bravo", "Charlie", "Delta"));

        await UpsertAsync(Catalogue("Alpha", "Bravo", "Inserted", "Charlie", "Delta"));

        Dictionary<string, int> sortOrders = await ReadSortOrdersAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sortOrders["Alpha"], Is.EqualTo(10));
            Assert.That(sortOrders["Bravo"], Is.EqualTo(20));
            Assert.That(sortOrders["Inserted"], Is.EqualTo(30));
            Assert.That(sortOrders["Charlie"], Is.EqualTo(40));
            Assert.That(sortOrders["Delta"], Is.EqualTo(50));
        }
    }

    [Test, Description("A catalogue that drops one entry and adds two later ones re-numbers in both directions at once, which is the shape the Hunting removal had.")]
    public async Task ShouldRenumberTheEraWhenEntriesMoveInBothDirectionsAsync()
    {
        string[] codes = NumberedCodes(_FIELD_SHAPE_ENTRY_COUNT);

        await UpsertAsync(Catalogue(codes));

        await DeleteAsync(codes[4]);

        string[] edited =
        [
            .. codes.Take(4),
            .. codes.Skip(5).Take(24),
            "Stone.AddedOne",
            "Stone.AddedTwo",
            .. codes.Skip(29)
        ];

        await UpsertAsync(Catalogue(edited));

        Dictionary<string, int> sortOrders = await ReadSortOrdersAsync();

        Assert.That(sortOrders, Is.EqualTo(edited.Select((code, index) => (code, (index + 1) * 10)).ToDictionary()));
    }

    [Test, Description("An era authored back to front takes every slot from the row that held it, which no single statement order can satisfy.")]
    public async Task ShouldRenumberTheEraWhenEveryEntrySwapsSlotsAsync()
    {
        await UpsertAsync(Catalogue("Alpha", "Bravo", "Charlie"));

        await UpsertAsync(Catalogue("Charlie", "Bravo", "Alpha"));

        Dictionary<string, int> sortOrders = await ReadSortOrdersAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sortOrders["Charlie"], Is.EqualTo(10));
            Assert.That(sortOrders["Bravo"], Is.EqualTo(20));
            Assert.That(sortOrders["Alpha"], Is.EqualTo(30));
        }
    }

    [Test, Description("A technology dropped from the catalogue still holds its slot, so the re-order it blocks fails whole rather than leaving parked values behind.")]
    public async Task ShouldLeaveSortOrdersUntouchedWhenAStaleRowBlocksTheReorderAsync()
    {
        await UpsertAsync(Catalogue("Alpha", "Bravo", "Charlie", "Delta"));

        // Bravo keeps its row and its slot, because the upsert never deletes a technology the request omits.
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var handler = new UpsertTechnologiesHandler(new NullLogger<UpsertTechnologiesHandler>(), context);

        Assert.That(
            async () => await handler.Handle(new UpsertTechnologiesRequest(Catalogue("Alpha", "Charlie", "Delta")), CancellationToken.None),
            Throws.InstanceOf<DbUpdateException>());

        Dictionary<string, int> sortOrders = await ReadSortOrdersAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sortOrders["Alpha"], Is.EqualTo(10));
            Assert.That(sortOrders["Bravo"], Is.EqualTo(20));
            Assert.That(sortOrders["Charlie"], Is.EqualTo(30));
            Assert.That(sortOrders["Delta"], Is.EqualTo(40));
        }
    }

    #endregion

    #region Helpers

    /// <summary>
    /// One era's catalogue, in the order the codes are given, with nothing on each entry but what the upsert insists on.
    /// </summary>
    private static UpsertTechnologyDto[] Catalogue(params string[] codes)
    {
        return [.. codes.Select(code => new UpsertTechnologyDto
        {
            Code = code,
            DisplayName = code,
            Era = TechnologyEra.Stone,
            DirectedRequired = 100
        })];
    }

    /// <summary>
    /// Sends one catalogue through the handler and asserts it was accepted.
    /// </summary>
    /// <remarks>
    /// A fresh context per upsert, the way the seed job is given one per request. Sharing one would leave the first pass's technologies tracked at their old
    /// sort orders, which is the state the re-order has to be read back from the database to see.
    /// </remarks>
    private async Task UpsertAsync(IReadOnlyCollection<UpsertTechnologyDto> technologies)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var handler = new UpsertTechnologiesHandler(new NullLogger<UpsertTechnologiesHandler>(), context);

        ServiceResultBase result = await handler.Handle(new UpsertTechnologiesRequest(technologies), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, $"Upsert failed: {string.Join("; ", result.Errors)}");
    }

    private static string[] NumberedCodes(int count)
    {
        return [.. Enumerable.Range(1, count).Select(number => $"Stone.Tech{number:D2}")];
    }

    /// <summary>
    /// Removes one technology's row, standing in for the hand cleanup a code dropped from the catalogue needs.
    /// </summary>
    private async Task DeleteAsync(string code)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Technologies.Remove(await context.Technologies.SingleAsync(technology => technology.Code == code));

        await context.SaveChangesAsync();
    }

    private async Task<Dictionary<string, int>> ReadSortOrdersAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.Technologies.ToDictionaryAsync(technology => technology.Code, technology => technology.SortOrder);
    }

    #endregion
}
