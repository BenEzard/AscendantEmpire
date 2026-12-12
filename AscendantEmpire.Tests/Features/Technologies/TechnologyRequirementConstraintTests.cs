using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Tests that the database enforces the rules on <c>technology.TechnologyRequirement</c>: one row per Technology, kind and filters, and no count below one.
/// </summary>
/// <remarks>
/// Containerised because it is the constraints themselves under test. The per-test database is restored from the migrated template, so this also proves the migration
/// created them.
/// </remarks>
[TestFixture]
internal class TechnologyRequirementConstraintTests : SqlServerTestBase
{
    private int _technologyId;

    [SetUp]
    public async Task SeedTechnologyAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        // Biomes and geographies are seeded by the Entity Setup Tool rather than by a migration, so the template database may not have them.
        foreach (BiomeType biomeType in (BiomeType[])[BiomeType.Arid, BiomeType.Grassland])
        {
            if (!await context.CampaignBiomes.AnyAsync(biome => biome.BiomeTypeId == biomeType))
            {
                context.CampaignBiomes.Add(new CampaignBiome
                {
                    BiomeTypeId = biomeType,
                    Name = biomeType.ToString(),
                    MovementCost = 1m,
                    IsTraversable = true,
                    MapEditorHtmlColor = "#7cb342"
                });
            }
        }

        if (!await context.CampaignGeographies.AnyAsync(geography => geography.CampaignMapGeographyTypeId == CampaignMapGeographyType.Hilly))
        {
            context.CampaignGeographies.Add(new CampaignGeography
            {
                CampaignMapGeographyTypeId = CampaignMapGeographyType.Hilly,
                Name = "Hilly",
                RelativeElevation = 1,
                MovementCost = 1m,
                IsWater = false,
                IsTraversable = true,
                MapEditorIcon = null,
                IsPaintableOnCampaignMap = true
            });
        }

        var technology = new Technology
        {
            Code = "RequirementConstraintTech",
            DisplayName = "Requirement Constraint Tech",
            IconPath = "/icons/tech.png",
            Era = TechnologyEra.Stone,
            SortOrder = 10,
            DirectedRequired = 100
        };

        context.Technologies.Add(technology);
        await context.SaveChangesAsync();

        _technologyId = technology.Id;
    }

    [Test, Description("A requirement for none of something is rejected, because it would always be met and so gate nothing.")]
    public async Task ShouldRejectWhenRequiredCountIsZeroAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyRequirements.Add(BuildRequirement(BiomeType.Arid, geography: null, requiredCount: 0));

        Assert.That(
            async () => await context.SaveChangesAsync(),
            Throws.InstanceOf<DbUpdateException>().With.InnerException.Message.Contains("CK_TechnologyRequirement_RequiredCount"));
    }

    [TestCase(BiomeType.Arid, CampaignMapGeographyType.Hilly, Description = "The same filters cannot be authored twice, since the two counts would disagree.")]
    [TestCase(BiomeType.Arid, null, Description = "A null geography collides, rather than being filtered out of the unique index.")]
    [TestCase(null, null, Description = "Two unfiltered rows collide, rather than being filtered out of the unique index.")]
    public async Task ShouldRejectWhenSameFiltersInsertedTwiceAsync(BiomeType? biome, CampaignMapGeographyType? geography)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyRequirements.Add(BuildRequirement(biome, geography));
        await context.SaveChangesAsync();

        context.TechnologyRequirements.Add(BuildRequirement(biome, geography, requiredCount: 3));

        Assert.That(
            async () => await context.SaveChangesAsync(),
            Throws.InstanceOf<DbUpdateException>().With.InnerException.Message.Contains("UX_TechnologyRequirement_Technology_Kind_Biome_Geography"));
    }

    [Test, Description("Requirements whose filters differ may coexist on one Technology, since each counts a different set of Settlements.")]
    public async Task ShouldAllowWhenFiltersDifferAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        TechnologyRequirement[] requirements =
        [
            BuildRequirement(BiomeType.Arid, geography: null),
            BuildRequirement(BiomeType.Grassland, geography: null),
            BuildRequirement(biome: null, CampaignMapGeographyType.Hilly),
            BuildRequirement(BiomeType.Arid, CampaignMapGeographyType.Hilly),
            BuildRequirement(biome: null, geography: null)
        ];

        context.TechnologyRequirements.AddRange(requirements);
        await context.SaveChangesAsync();

        Assert.That(
            await context.TechnologyRequirements.CountAsync(requirement => requirement.TechnologyId == _technologyId),
            Is.EqualTo(requirements.Length));
    }

    private TechnologyRequirement BuildRequirement(BiomeType? biome, CampaignMapGeographyType? geography, int requiredCount = 1)
    {
        return new TechnologyRequirement
        {
            TechnologyId = _technologyId,
            Kind = TechnologyRequirementKind.SettlementCount,
            RequiredCount = requiredCount,
            BiomeTypeId = biome,
            CampaignMapGeographyTypeId = geography
        };
    }
}
