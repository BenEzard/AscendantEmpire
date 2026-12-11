using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Structures.Classes;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;

namespace AscendantEmpire.Tests.Features.Structures;

/// <summary>
/// Pure tests for the shared construction filters - no database, because each is a single predicate over an <see cref="IQueryable{T}"/>.
/// </summary>
[TestFixture]
internal class StructureInstanceQueryExtensionsTests
{
    private static readonly StructureInstance _complete = new() { Id = 1, CompletedOnTurnId = 7 };
    private static readonly StructureInstance _underConstruction = new() { Id = 2, CompletedOnTurnId = null };

    [Test, Description("Only a structure with no completion turn is under construction, so the end-of-turn build never advances a finished one.")]
    public void WhereUnderConstruction_KeepsOnlyStructuresWithNoCompletion()
    {
        int[] ids = [.. new[] { _complete, _underConstruction }.AsQueryable().WhereUnderConstruction().Select(structure => structure.Id)];

        Assert.That(ids, Is.EqualTo(new[] { 2 }));
    }

    [Test, Description("Only a structure with a completion turn is complete, which is the one fact every reader of a finished structure should share.")]
    public void WhereComplete_KeepsOnlyCompletedStructures()
    {
        int[] ids = [.. new[] { _complete, _underConstruction }.AsQueryable().WhereComplete().Select(structure => structure.Id)];

        Assert.That(ids, Is.EqualTo(new[] { 1 }));
    }

    [Test, Description("A settlement is complete only when its structure is, so a site still being built is not treated as a founded settlement.")]
    public void SettlementWhereComplete_KeepsOnlySettlementsWithCompletedStructures()
    {
        Settlement[] settlements =
        [
            new() { Id = 10, StructureInstance = _complete },
            new() { Id = 20, StructureInstance = _underConstruction }
        ];

        int[] ids = [.. settlements.AsQueryable().WhereComplete().Select(settlement => settlement.Id)];

        Assert.That(ids, Is.EqualTo(new[] { 10 }));
    }
}
