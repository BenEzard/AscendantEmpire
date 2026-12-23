using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

namespace AscendantEmpire.Tests.Features.DatabaseSeeding;

/// <summary>
/// Tests for <see cref="BuildingSeedData"/>: the authored shape of the building catalogue.
/// </summary>
[TestFixture]
internal class BuildingSeedDataTests
{
    [Test, Description("No two buildings share a code, because the upsert matches on it and refuses a request that repeats one.")]
    public void ShouldGiveEveryBuildingADistinctCode()
    {
        Assert.That(BuildingSeedData.Build().Select(building => building.Code), Is.Unique);
    }
}
