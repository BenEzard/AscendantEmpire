using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Tests what the database enforces on <c>technology.TechnologyMapResourceYieldGrant</c>, and that <c>technology.DeleteTechnology</c> clears it.
/// </summary>
/// <remarks>
/// Containerised because the constraints and the procedure are what is under test. The unique index needs <c>HasFilter(null)</c>, which EF would otherwise replace with a
/// filter that lets two grants for every terrain sit side by side.
/// </remarks>
[TestFixture]
internal class TechnologyMapResourceYieldGrantConstraintTests : SqlServerTestBase
{
    private const string _TECHNOLOGY_CODE = "YieldGrantConstraintTech";

    private int _technologyId;
    private int _mapResourceTypeId;

    [SetUp]
    public async Task SeedCatalogueAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var technology = new Technology
        {
            Code = _TECHNOLOGY_CODE,
            DisplayName = _TECHNOLOGY_CODE,
            IconPath = "/icons/tech.png",
            Era = TechnologyEra.Stone,
            SortOrder = 10,
            DirectedRequired = 100
        };
        MapResourceType type = SeededGrantTargets.BuildMapResourceType("yield-grant-birds");

        context.Technologies.Add(technology);
        context.MapResourceTypes.Add(type);
        await context.SaveChangesAsync();

        _technologyId = technology.Id;
        _mapResourceTypeId = type.Id;
    }

    [Test, Description("One Technology cannot grant the same MapResourceType twice for every terrain, because null terrain must collide in the unique index.")]
    public async Task ShouldRejectASecondGrantForTheSameTypeAndTerrainAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyMapResourceYieldGrants.Add(BuildGrant(maximumBonus: 100));
        await context.SaveChangesAsync();
        context.TechnologyMapResourceYieldGrants.Add(BuildGrant(maximumBonus: 50));

        Assert.That(async () => await context.SaveChangesAsync(), Throws.InstanceOf<DbUpdateException>());
    }

    [Test, Description("A bonus that is not above 0 is rejected, because the harvest never gives less than the normal yield.")]
    public async Task ShouldRejectABonusThatIsNotAboveZeroAsync([Values(0, -100)] long maximumBonus)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyMapResourceYieldGrants.Add(BuildGrant(maximumBonus));

        Assert.That(async () => await context.SaveChangesAsync(), Throws.InstanceOf<DbUpdateException>());
    }

    [Test, Description("Deleting a Technology takes its MapResource grants with it, which the foreign keys would otherwise refuse.")]
    public async Task ShouldDeleteATechnologyWithMapResourceGrantsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyMapResourceYieldGrants.Add(BuildGrant(maximumBonus: 100));
        context.TechnologyMapResourceUnlockGrants.Add(new TechnologyMapResourceUnlockGrant { TechnologyId = _technologyId, MapResourceTypeId = _mapResourceTypeId });
        context.TechnologyMapResourceDiscoveryGrants.Add(new TechnologyMapResourceDiscoveryGrant { TechnologyId = _technologyId, MapResourceTypeId = _mapResourceTypeId, FlatValue = 50 });
        await context.SaveChangesAsync();

        await context.Database.ExecuteSqlAsync($"EXEC technology.DeleteTechnology @Code = {_TECHNOLOGY_CODE}");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.Technologies.AnyAsync(technology => technology.Id == _technologyId), Is.False);
            Assert.That(await context.TechnologyMapResourceYieldGrants.AnyAsync(grant => grant.TechnologyId == _technologyId), Is.False);
            Assert.That(await context.TechnologyMapResourceUnlockGrants.AnyAsync(grant => grant.TechnologyId == _technologyId), Is.False);
            Assert.That(await context.TechnologyMapResourceDiscoveryGrants.AnyAsync(grant => grant.TechnologyId == _technologyId), Is.False);
        }
    }

    private TechnologyMapResourceYieldGrant BuildGrant(long maximumBonus)
    {
        return new TechnologyMapResourceYieldGrant { TechnologyId = _technologyId, MapResourceTypeId = _mapResourceTypeId, MaximumBonus = maximumBonus };
    }
}
