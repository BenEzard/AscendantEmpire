using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.BackendContracts.Settlements.UpsertBuildings;
using AscendantEmpire.Domain.Enums.Settlements;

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

    [Test, Description("Each storage building can be built at its own tier and no other.")]
    [TestCase(BuildingSeedData.STORAGE_PIT_CODE, SettlementTier.Camp)]
    [TestCase(BuildingSeedData.VILLAGE_CENTRE_CODE, SettlementTier.Village)]
    public void ShouldLimitEachStorageBuildingToItsOwnTier(string code, SettlementTier tier)
    {
        UpsertBuildingDto building = Find(code);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(building.MinSettlementTier, Is.EqualTo(tier));
            Assert.That(building.MaxSettlementTier, Is.EqualTo(tier));
        }
    }

    [Test, Description("Each storage building grants what its tier grants today, so moving storage onto buildings changes no settlement's capacity.")]
    [TestCase(BuildingSeedData.STORAGE_PIT_CODE, SettlementTier.Camp)]
    [TestCase(BuildingSeedData.VILLAGE_CENTRE_CODE, SettlementTier.Village)]
    public void ShouldGrantTheStorageItsTierGrantsToday(string code, SettlementTier tier)
    {
        UpsertBuildingStorageGrantDto grant = Find(code).StorageGrants.Single();

        bool isAuthored = SettlementStorageRules.TryGetGenericPoolCapacity(tier, out long tierCapacity);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isAuthored, Is.True);
            Assert.That(grant.StorageClassCode, Is.Null);
            Assert.That(grant.Capacity, Is.EqualTo(tierCapacity));
        }
    }

    [Test, Description("Each storage building stands once per settlement with no empire-wide cap, since every completed settlement of its tier is granted one.")]
    [TestCase(BuildingSeedData.STORAGE_PIT_CODE)]
    [TestCase(BuildingSeedData.VILLAGE_CENTRE_CODE)]
    public void ShouldAllowOneStorageBuildingPerSettlementWithNoEmpireCap(string code)
    {
        UpsertBuildingDto building = Find(code);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(building.CoExistInSettlement, Is.EqualTo(1));
            Assert.That(building.CoExistInEmpire, Is.Null);
        }
    }

    private static UpsertBuildingDto Find(string code)
    {
        return BuildingSeedData.Build().Single(building => building.Code == code);
    }
}
