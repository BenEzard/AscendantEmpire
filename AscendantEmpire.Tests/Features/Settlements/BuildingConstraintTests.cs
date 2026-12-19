using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Settlements;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests that the database itself refuses a building the upsert would refuse, since the catalogue may also be edited by hand.
/// </summary>
/// <remarks>
/// Containerised because it is the constraints themselves under test, which the in-memory provider does not enforce.
/// </remarks>
[TestFixture]
internal class BuildingConstraintTests : SqlServerTestBase
{
    [Test, Description("A second general storage grant is refused, which relies on the unique index not filtering out its null class.")]
    public async Task ShouldRefuseASecondGenericGrantForOneBuildingAsync()
    {
        Building building = CreateBuilding();
        building.StorageGrants.Add(new BuildingStorageGrant { Capacity = 1_000 });
        building.StorageGrants.Add(new BuildingStorageGrant { Capacity = 2_000 });

        await AssertRefusedAsync(building, "UX_BuildingStorageGrant_Building_StorageClass");
    }

    [Test, Description("A maximum tier below the minimum is refused, since no settlement could ever construct the building.")]
    public async Task ShouldRefuseAMaximumTierBelowTheMinimumAsync()
    {
        Building building = CreateBuilding();
        building.MinSettlementTier = SettlementTier.Village;
        building.MaxSettlementTier = SettlementTier.Camp;

        await AssertRefusedAsync(building, "CK_Building_TierRange");
    }

    [Test, Description("A grant of nothing is refused, because a building that grants no storage has no row.")]
    public async Task ShouldRefuseAGrantOfNothingAsync()
    {
        Building building = CreateBuilding();
        building.StorageGrants.Add(new BuildingStorageGrant { Capacity = 0 });

        await AssertRefusedAsync(building, "CK_BuildingStorageGrant_Capacity");
    }

    [Test, Description("No settlement limit is stored as null rather than being replaced by the default of 1.")]
    public async Task ShouldStoreNoSettlementLimitAsNullAsync()
    {
        Building building = CreateBuilding();
        building.CoExistInSettlement = null;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Buildings.Add(building);
            await context.SaveChangesAsync();
        }

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Building stored = await verify.Buildings.SingleAsync();

        Assert.That(stored.CoExistInSettlement, Is.Null);
    }

    private static Building CreateBuilding()
    {
        return new Building
        {
            Code = "test-building",
            DisplayName = "Test Building",
            ImagePath = "/test.svg",
            MinSettlementTier = SettlementTier.Village,
            MaxHitPoints = 1_000
        };
    }

    private async Task AssertRefusedAsync(Building building, string constraintName)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Buildings.Add(building);

        DbUpdateException? refusal = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());

        Assert.That(refusal?.InnerException?.Message, Does.Contain(constraintName));
    }
}
