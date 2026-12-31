using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.DatabaseSeeding.Steps;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.BackendContracts.Assets;
using AscendantEmpire.BackendContracts.Biomes;
using AscendantEmpire.BackendContracts.Technologies;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.System;
using AscendantEmpire.Domain.Enums.Technologies;

namespace AscendantEmpire.Tests.Features.DatabaseSeeding;

/// <summary>
/// Tests that the hand-authored technology catalogue is internally coherent and starts a game the way the design says it should.
/// </summary>
/// <remarks>
/// <para>
/// No database — <see cref="TechnologySeedData"/> is a static builder and every check here is over the payload it returns, before any handler sees it.
/// </para>
/// <para>
/// These pin what the catalogue cannot enforce for itself: that every experience type a technology names actually exists, and that the prerequisite graph is well
/// formed. All of it used to be guaranteed by the generator that wrote this file; now that it is authored by hand, these tests are what stands in its place. The
/// sibling fixtures do the same for the starter Assets and unit templates.
/// </para>
/// <para>
/// The graph checks deliberately repeat validation <c>UpsertTechnologiesHandler</c> already performs on every request. The handler's own fixture needs a
/// database and fails with a rejected batch; these run with none, and name the offending codes.
/// </para>
/// <para>
/// The equivalent end-to-end assertions live in <c>StarterTechnologyTests</c>, which runs real game setup against the real seed - but that fixture needs the
/// SQL Server container, so it cannot be relied on to catch a rename in a routine run. These cost nothing and always run.
/// </para>
/// </remarks>
[TestFixture]
internal class TechnologySeedDataTests
{
    private readonly IReadOnlyCollection<UpsertTechnologyDto> _technologies = TechnologySeedData.Build();
    private readonly IReadOnlyCollection<UpsertExperienceTypeDto> _experienceTypes = ExperienceTypeSeedData.Build();

    [Test, Description("Every experience type code a technology names resolves to a seeded ExperienceType, so a typo fails here rather than rejecting the whole seed batch.")]
    public void ShouldResolveEveryExperienceTypeCodeAgainstTheSeededCatalogue()
    {
        IEnumerable<string> definedCodes = _experienceTypes.Select(experienceType => experienceType.Code);

        string[] undefinedCodes = [.. _technologies
            .SelectMany(technology => technology.ExperienceTypeCodes)
            .Distinct()
            .Except(definedCodes)];

        Assert.That(undefinedCodes, Is.Empty, $"Experience type codes named by a technology but not seeded: {string.Join(", ", undefinedCodes)}");
    }

    [Test, Description("Every Asset a technology grants is seeded under a code spelled out in the catalogue, so a rename fails here rather than rejecting the whole seed batch.")]
    public void ShouldGrantOnlyAssetsTheCatalogueSpellsOut()
    {
        IEnumerable<UpsertAssetCategoryDto> categories = AssetSeedData.Build().SelectMany(metaCategory => metaCategory.Categories);
        string?[] explicitCodes = [.. categories.SelectMany(category => category.Assets.Concat(category.Groups.SelectMany(group => group.Assets))).Select(asset => asset.Code)];

        string[] grantedCodes = [.. _technologies
            .SelectMany(technology => technology.Grants)
            .Where(grant => grant.TargetType == TechnologyGrantTargetType.Asset)
            .Select(grant => grant.TargetCode)];

        Assert.That(grantedCodes, Is.Not.Empty.And.SubsetOf(explicitCodes));
    }

    [Test, Description("Mastering hilly terrain teaches both halves of cliff work, under codes the component seed creates, so a rename cannot reject the whole seed batch.")]
    public void ShouldGrantRockClimbingAndAbseilingFromHillyTerrainMastery()
    {
        IEnumerable<string> seededComponentCodes = UnitComponentSeedData.Build().Components.Select(component => component.Code);

        string[] grantedCodes = [.. _technologies
            .Single(technology => technology.Code == "TerrainMasteryHilly").Grants
            .Where(grant => grant.TargetType == TechnologyGrantTargetType.UnitComponent)
            .Select(grant => grant.TargetCode)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(grantedCodes, Is.EquivalentTo(new[] { "rock-climbing", "abseiling" }));
            Assert.That(grantedCodes, Is.SubsetOf(seededComponentCodes));
        }
    }

    [Test, Description("Every starter technology code game setup demands resolves to a seeded Technology, which guards a set that is empty today but breaks game creation the moment it is not.")]
    public void ShouldSeedATechnologyForEveryStarterCode()
    {
        IEnumerable<string> seededCodes = _technologies.Select(technology => technology.Code);

        // Case-insensitive, to match how GameSetupService itself tests for a missing starter - a code that differs only in case resolves there and must here too.
        string[] missingCodes = [.. GameSetupService.StarterTechnologyCodes.Except(seededCodes, StringComparer.OrdinalIgnoreCase)];

        Assert.That(missingCodes, Is.Empty, $"Starter technology codes with no seeded Technology: {string.Join(", ", missingCodes)}");
    }

    // --- The prerequisite graph ------------------------------------------------------

    [Test, Description("No two technologies share a code, because the upsert matches rows on it and rejects the whole batch when one repeats.")]
    public void ShouldAuthorEveryTechnologyCodeOnlyOnce()
    {
        string[] repeatedCodes = [.. _technologies
            .GroupBy(technology => technology.Code)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .Order()];

        Assert.That(repeatedCodes, Is.Empty, $"Technology codes authored more than once: {string.Join(", ", repeatedCodes)}");
    }

    [Test, Description("No two technologies share a display name, because the upsert rejects a repeat and two identically labelled nodes cannot be told apart in the tree viewer.")]
    public void ShouldAuthorEveryDisplayNameOnlyOnce()
    {
        string[] repeatedDisplayNames = [.. _technologies
            .GroupBy(technology => technology.DisplayName)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .Order()];

        Assert.That(repeatedDisplayNames, Is.Empty, $"Display names authored more than once: {string.Join(", ", repeatedDisplayNames)}");
    }

    [Test, Description("No technology names itself as a prerequisite, which is a cycle of length one and would leave it undiscoverable by any route.")]
    public void ShouldNotMakeATechnologyItsOwnPrerequisite()
    {
        string[] selfPrerequisites = [.. _technologies
            .Where(technology => technology.Prerequisites.Any(prerequisite => prerequisite.PrerequisiteTechnologyCode == technology.Code))
            .Select(technology => technology.Code)
            .Order()];

        Assert.That(selfPrerequisites, Is.Empty, $"Technologies naming themselves as a prerequisite: {string.Join(", ", selfPrerequisites)}");
    }

    [Test, Description("No technology names the same prerequisite twice, since the edge is keyed on the pair and the repeat is rejected rather than quietly collapsed.")]
    public void ShouldNameEachPrerequisiteOnlyOncePerTechnology()
    {
        string[] withRepeatedPrerequisites = [.. _technologies
            .Where(technology => technology.Prerequisites
                .GroupBy(prerequisite => prerequisite.PrerequisiteTechnologyCode)
                .Any(group => group.Count() > 1))
            .Select(technology => technology.Code)
            .Order()];

        Assert.That(withRepeatedPrerequisites, Is.Empty, $"Technologies naming the same prerequisite more than once: {string.Join(", ", withRepeatedPrerequisites)}");
    }

    [Test, Description("Every prerequisite code resolves to a technology in the catalogue, so a typo or a deleted technology fails here rather than rejecting the whole seed batch.")]
    public void ShouldResolveEveryPrerequisiteCodeAgainstTheCatalogue()
    {
        IEnumerable<string> authoredCodes = _technologies.Select(technology => technology.Code);

        // Ordinal, because the handler resolves a prerequisite by exact code - a code differing only in case does not resolve there, so it must not here.
        string[] unresolvableCodes = [.. _technologies
            .SelectMany(technology => technology.Prerequisites)
            .Select(prerequisite => prerequisite.PrerequisiteTechnologyCode)
            .Except(authoredCodes)
            .Order()];

        Assert.That(unresolvableCodes, Is.Empty, $"Prerequisite codes named by a technology but not authored: {string.Join(", ", unresolvableCodes)}");
    }

    [Test, Description("The prerequisite graph is acyclic, because every technology in a cycle, and everything behind it, is permanently undiscoverable.")]
    public void ShouldLeaveThePrerequisiteGraphAcyclic()
    {
        HashSet<string> authoredCodes = [.. _technologies.Select(technology => technology.Code)];
        Dictionary<string, string[]> prerequisitesByCode = [];

        foreach (UpsertTechnologyDto technology in _technologies)
        {
            // Edges naming a code that is not authored are dropped rather than walked: one can never be met, so counting it would report everything behind it
            // as cyclic and bury the real failure, which ShouldResolveEveryPrerequisiteCodeAgainstTheCatalogue reports on its own.
            //
            // Assigned through the indexer rather than built with ToDictionary so that a repeated code cannot throw here - that is
            // ShouldAuthorEveryTechnologyCodeOnlyOnce's failure to report, not this test's.
            prerequisitesByCode[technology.Code] = [.. technology.Prerequisites
                .Select(prerequisite => prerequisite.PrerequisiteTechnologyCode)
                .Where(authoredCodes.Contains)];
        }

        Dictionary<string, List<string>> dependentsByCode = prerequisitesByCode.Keys.ToDictionary(code => code, _ => new List<string>());
        Dictionary<string, int> unmetCountsByCode = prerequisitesByCode.ToDictionary(entry => entry.Key, entry => entry.Value.Length);

        foreach ((string code, string[] prerequisites) in prerequisitesByCode)
        {
            foreach (string prerequisite in prerequisites)
            {
                dependentsByCode[prerequisite].Add(code);
            }
        }

        // Kahn's algorithm, mirroring UpsertTechnologiesHandler.FindPrerequisiteCycleAsync: repeatedly take the technologies whose every prerequisite has
        // already been taken. Whatever is still standing when nothing more can be taken is in a cycle, or downstream of one.
        Queue<string> discoverable = new(unmetCountsByCode.Where(entry => entry.Value == 0).Select(entry => entry.Key));

        while (discoverable.Count > 0)
        {
            string discovered = discoverable.Dequeue();

            foreach (string dependent in dependentsByCode[discovered])
            {
                unmetCountsByCode[dependent]--;

                if (unmetCountsByCode[dependent] == 0)
                {
                    discoverable.Enqueue(dependent);
                }
            }
        }

        string[] undiscoverableCodes = [.. unmetCountsByCode
            .Where(entry => entry.Value > 0)
            .Select(entry => entry.Key)
            .Order()];

        Assert.That(undiscoverableCodes, Is.Empty, $"Technologies in or behind a prerequisite cycle: {string.Join(", ", undiscoverableCodes)}");
    }

    [Test, Description("Every authored requirement needs at least one of what it counts, because the upsert rejects the whole batch otherwise.")]
    public void ShouldRequireAtLeastOneOfWhateverEachRequirementCounts()
    {
        Assert.That(
            _technologies.SelectMany(technology => technology.Requirements).Select(requirement => requirement.RequiredCount),
            Is.Not.Empty.And.All.GreaterThanOrEqualTo(1));
    }

    [Test, Description("A technology with a requirement never has a null description, since the upsert keeps the stored prompt when given null.")]
    public void ShouldGiveEveryTechnologyWithARequirementADescription()
    {
        string?[] descriptions = [.. _technologies.Where(technology => technology.Requirements.Count > 0).Select(technology => technology.Description)];

        Assert.That(descriptions, Is.Not.Empty.And.None.Null);
    }

    [Test, Description("No grant gives only a percentage to a biome whose base is 0, because a percentage scales the base alone and the technology would silently do nothing.")]
    public void ShouldNeverGrantOnlyAPercentageOfAZeroBase()
    {
        (BiomeType Biome, TileResource Resource)[] zeroBases = GetZeroBases();

        string[] ineffectiveCodes = [.. _technologies
            .Where(technology => technology.YieldModifierGrants.Any(grant =>
                grant.FlatValue == 0 && grant.BiomeTypeId is BiomeType biome && zeroBases.Contains((biome, grant.Resource))))
            .Select(technology => technology.Code)];

        Assert.That(ineffectiveCodes, Is.Empty, $"Technologies granting a percentage of nothing: {string.Join(", ", ineffectiveCodes)}");
    }

    [Test, Description("A yield that starts at 0 is opened by one technology, which every other technology raising it needs first, so no bonus is a way round the gate.")]
    public void ShouldOpenEachZeroBaseThroughASingleTechnology()
    {
        // Mandatory edges only: an optional prerequisite can be skipped, so it does not hold a gate shut.
        ILookup<string, string> mandatoryPrerequisites = _technologies
            .SelectMany(technology => technology.Prerequisites, (technology, prerequisite) => (technology.Code, Prerequisite: prerequisite))
            .Where(edge => edge.Prerequisite.PrerequisiteKind == TechnologyPrerequisiteKind.Mandatory)
            .ToLookup(edge => edge.Code, edge => edge.Prerequisite.PrerequisiteTechnologyCode);

        string[][] openersByYield = [.. GetZeroBases()
            .Select(zeroBase => _technologies
                .Where(technology => technology.YieldModifierGrants.Any(grant =>
                    grant.FlatValue > 0 && grant.Resource == zeroBase.Resource && (grant.BiomeTypeId is null || grant.BiomeTypeId == zeroBase.Biome)))
                .Select(technology => technology.Code)
                .ToArray())
            .Where(raisers => raisers.Length > 0)
            .Select(raisers => raisers.Where(code => !GetAncestors(code, mandatoryPrerequisites).Overlaps(raisers)).ToArray())];

        Assert.That(openersByYield, Is.Not.Empty.And.All.Length.EqualTo(1));
    }

    private static HashSet<string> GetAncestors(string code, ILookup<string, string> prerequisitesByCode)
    {
        HashSet<string> ancestors = [];
        Queue<string> pending = new(prerequisitesByCode[code]);

        while (pending.TryDequeue(out string? ancestor))
        {
            if (ancestors.Add(ancestor))
            {
                foreach (string prerequisite in prerequisitesByCode[ancestor])
                {
                    pending.Enqueue(prerequisite);
                }
            }
        }

        return ancestors;
    }

    private static (BiomeType Biome, TileResource Resource)[] GetZeroBases()
    {
        return [.. BiomeSeedData.Build()
            .SelectMany(_ => Enum.GetValues<TileResource>(), (biome, resource) => (Biome: biome, Resource: resource))
            .Where(pair => GetBaseValue(pair.Biome, pair.Resource) == 0)
            .Select(pair => (pair.Biome.BiomeType, pair.Resource))];
    }

    private static int? GetBaseValue(AddOrUpdateCampaignMapBiomeDto biome, TileResource resource)
    {
        return resource switch
        {
            TileResource.Forage => biome.BaseForageValue,
            TileResource.Hunt => biome.BaseHuntValue,
            TileResource.Fish => biome.BaseFishValue,
            TileResource.RiverFish => biome.BaseRiverFishValue,
            TileResource.Fodder => biome.BaseFodderValue,
            TileResource.Wood => biome.BaseWoodValue,
            TileResource.Stone => biome.BaseStoneValue,
            TileResource.Bone => biome.BaseBoneValue,
            _ => throw new ArgumentOutOfRangeException(nameof(resource), resource, "Not a tile resource.")
        };
    }

    [Test, Description("The seed step runs after the terrain and MapResourceTypes its requirements and grants name, or a fresh database would reject the catalogue.")]
    public void ShouldSeedWhatTheTechnologiesNameBeforeThem()
    {
        Assert.That(new TechnologySeedStep().DependsOn, Is.SupersetOf(new[] { SeedTarget.Biomes, SeedTarget.Geographies, SeedTarget.MapResourceTypes }));
    }

    [Test, Description("Exactly the seeded MapResources that require research are granted by a technology, so none is locked for good and no grant does nothing.")]
    public void ShouldGrantExactlyTheMapResourcesThatRequireResearch()
    {
        Dictionary<string, int> assetIdsByCode = MapResourceTypeSeedData.AssetCodes.Distinct().Select((code, index) => (code, index)).ToDictionary(asset => asset.code, asset => asset.index + 1);

        IEnumerable<string> gatedCodes = MapResourceTypeSeedData.Build(assetIdsByCode).Types.Where(type => type.RequiresResearchToExtract).Select(type => type.Code);

        IEnumerable<string> grantedCodes = _technologies
            .SelectMany(technology => technology.Grants)
            .Where(grant => grant.TargetType == TechnologyGrantTargetType.MapResourceType)
            .Select(grant => grant.TargetCode)
            .Distinct();

        Assert.That(grantedCodes, Is.EquivalentTo(gatedCodes));
    }

    [Test, Description("Every yield bonus names a seeded MapResource that Settlements harvest and that can be bonused, so a rename fails here rather than rejecting the whole seed batch.")]
    public void ShouldGrantYieldBonusesOnlyToSeededMapResourcesThatCanHaveOne()
    {
        Dictionary<string, int> assetIdsByCode = MapResourceTypeSeedData.AssetCodes.Distinct().Select((code, index) => (code, index)).ToDictionary(asset => asset.code, asset => asset.index + 1);

        IEnumerable<string> bonusableCodes = MapResourceTypeSeedData.Build(assetIdsByCode).Types
            .Where(type => type.IsRenewable && !type.IsDistribution && ExtractionRateCalculator.BASE_STRIP_RATES.ContainsKey(type.ExtractionMethod))
            .Select(type => type.Code);

        Assert.That(_technologies.SelectMany(technology => technology.MapResourceYieldGrants).Select(grant => grant.MapResourceTypeCode), Is.SubsetOf(bonusableCodes));
    }
}
