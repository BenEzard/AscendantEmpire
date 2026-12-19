using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.BackendContracts.Settlements.UpsertBuildings;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Settlements;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests that the building upsert saves in an order the database accepts.
/// </summary>
/// <remarks>
/// Containerised because the risk is the self-referencing foreign key and the unique grant index, neither of which the in-memory provider enforces.
/// </remarks>
[TestFixture]
internal class UpsertBuildingsPersistenceTests : SqlServerTestBase
{
    [Test, Description("An upgrade listed first is inserted after its parent, and re-seeding swaps a class grant and reprices the general one without tripping the unique index.")]
    public async Task ShouldInsertThenReseedAnUpgradeAndItsGrantsAsync()
    {
        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.StorageClasses.AddRange(
                new StorageClass { Code = "TestArmoury", DisplayName = "Test Armoury" },
                new StorageClass { Code = "TestGranary", DisplayName = "Test Granary" });
            await seed.SaveChangesAsync();
        }

        UpsertBuildingDto hall = CreateBuilding("hall");
        UpsertBuildingDto greatHall = CreateBuilding("great-hall") with { UpgradesFromCode = "hall" };

        await UpsertAsync(
            greatHall with { StorageGrants = [new UpsertBuildingStorageGrantDto(null, 10), new UpsertBuildingStorageGrantDto("TestArmoury", 5)] },
            hall);

        await UpsertAsync(
            greatHall with { StorageGrants = [new UpsertBuildingStorageGrantDto("testgranary", 7), new UpsertBuildingStorageGrantDto(null, 20)] });

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Building stored = await context.Buildings
            .Include(building => building.UpgradesFrom)
            .Include(building => building.StorageGrants)
            .ThenInclude(grant => grant.StorageClass)
            .SingleAsync(building => building.Code == "great-hall");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.UpgradesFrom?.Code, Is.EqualTo("hall"));
            Assert.That(
                stored.StorageGrants.Select(grant => (grant.StorageClass?.Code, grant.Capacity)),
                Is.EquivalentTo(new (string?, long)[] { (null, 20), ("TestGranary", 7) }));
        }
    }

    private static UpsertBuildingDto CreateBuilding(string code)
    {
        return new UpsertBuildingDto
        {
            Code = code,
            DisplayName = code,
            ImagePath = "/test.svg",
            MinSettlementTier = SettlementTier.Village,
            BuildPointsRequired = 1_000,
            MaxHitPoints = 1_000
        };
    }

    private async Task UpsertAsync(params UpsertBuildingDto[] buildings)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var handler = new UpsertBuildingsHandler(new NullLogger<UpsertBuildingsHandler>(), context);

        ServiceResultBase result = await handler.Handle(new UpsertBuildingsRequest(buildings), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }
}
