using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Technologies;
using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Technologies.Handlers;

public record UpsertTechnologiesRequest(IReadOnlyCollection<UpsertTechnologyDto> Technologies) : IRequest<ServiceResultBase>;

/// <summary>
/// Creates or updates technologies and their costs, prerequisites, grants and experience mappings, matching on Code.
/// </summary>
/// <remarks>
/// <para>
/// The same path the seed and the Entity Setup Tool both take, so seeding and hand-editing cannot diverge in how a row is matched or written.
/// </para>
/// <para>
/// Derive, then validate, then write - the whole request is checked before anything is touched, so a bad entry anywhere fails the lot rather than leaving
/// half a catalogue behind. Two checks here cannot be delegated to the database: that the prerequisite graph is <b>acyclic</b>, and that every grant target
/// and cost Asset <b>resolves</b>, since a grant's target carries no foreign key.
/// </para>
/// <para>
/// Child collections are replaced wholesale, but by <b>keyed upsert</b> rather than delete-and-reinsert: deleting and re-adding the same primary key in one
/// <c>SaveChanges</c> is not reliably ordered, and the keyed form also leaves untouched rows alone. Costs, grants and experience mappings are compared in
/// id-space because their targets must already exist; prerequisites are compared in code-space, because a prerequisite may point at a Technology being
/// created by this same request and so have no id yet.
/// </para>
/// <para>
/// <b>Sort order is written in two passes, because <c>UX_Technology_Era_SortOrder</c> is enforced per statement.</b> SortOrder is positional, so an entry added
/// or removed re-numbers every entry after it, and each of those is its own <c>UPDATE</c>: a row moving into a slot its neighbour has not vacated yet is
/// refused. EF's own ordering happens to walk a shift like that safely, but it cannot help where two rows trade slots - there no order exists. So every moving
/// row is first parked at the negative of its own id - unique by construction, and disjoint from every value the catalogue uses - and only then given its final
/// value. The two saves share a transaction, so a failure in the second cannot leave the catalogue holding parked values.
/// </para>
/// </remarks>
internal class UpsertTechnologiesHandler(
    ILogger<UpsertTechnologiesHandler> logger,
    AscendantEmpireContext context
    ) : IRequestHandler<UpsertTechnologiesRequest, ServiceResultBase>
{
    private const int _SORT_ORDER_STEP = 10;

    /// <summary>
    /// The comparer every code comparison in this handler uses, matching the collation the codes are stored and indexed under.
    /// </summary>
    private static readonly StringComparer _CODE_COMPARER = StringComparer.OrdinalIgnoreCase;

    public async Task<ServiceResultBase> Handle(
        UpsertTechnologiesRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Technologies.Count == 0)
        {
            return Fail("At least one technology must be provided.");
        }

        // --- Step 1: Derive sort orders before touching the database. ---
        // Numbered within the era rather than across the whole request, because the uniqueness constraint is on (Era, SortOrder).
        var plan = request.Technologies
            .GroupBy(dto => dto.Era)
            .SelectMany(era => era.Select((dto, index) => new TechnologyPlan(dto, dto.SortOrder ?? (index + 1) * _SORT_ORDER_STEP)))
            .ToArray();

        List<string> errors = [];

        ValidateShape(plan, errors);

        if (errors.Count > 0)
        {
            return Fail(errors);
        }

        // --- Step 2: Load everything the request references, in bulk. ---
        string[] requestCodes = [.. plan.Select(item => item.Dto.Code)];

        Dictionary<string, Technology> existingTechnologies = await context.Technologies
            .Where(technology => requestCodes.Contains(technology.Code))
            .ToDictionaryAsync(technology => technology.Code, _CODE_COMPARER, cancellationToken);

        // Prerequisites may name a Technology the request does not mention, so those have to be looked up too.
        string[] prerequisiteCodes = [.. plan
            .SelectMany(item => item.Dto.Prerequisites)
            .Select(prerequisite => prerequisite.PrerequisiteTechnologyCode)
            .Distinct()
            .Where(code => !existingTechnologies.ContainsKey(code))];

        Dictionary<string, Technology> referencedTechnologies = prerequisiteCodes.Length > 0
            ? await context.Technologies
                .Where(technology => prerequisiteCodes.Contains(technology.Code))
                .ToDictionaryAsync(technology => technology.Code, _CODE_COMPARER, cancellationToken)
            : [];

        ReferenceLookups lookups = await LoadReferenceLookupsAsync(plan, cancellationToken);

        // --- Step 3: Resolve every reference, collecting what cannot be resolved. ---
        // A code in the request that is neither already in the database nor defined by this request has nothing to point at.
        HashSet<string> knownTechnologyCodes = new(
            [.. requestCodes, .. existingTechnologies.Keys, .. referencedTechnologies.Keys],
            _CODE_COMPARER);

        ValidateReferences(plan, knownTechnologyCodes, lookups, errors);

        if (errors.Count > 0)
        {
            return Fail(errors);
        }

        // --- Step 4: Reject cycles. The database cannot express this. ---
        // A cycle makes every Technology in it permanently unreachable, and the availability reconcile never settles. Checked in code-space so that
        // technologies being created by this request count as nodes, and against the graph as it will be once the request is applied - the request
        // replaces a Technology's own edges, and leaves everything else's alone.
        string[] cycle = await FindPrerequisiteCycleAsync(plan, cancellationToken);

        if (cycle.Length > 0)
        {
            return Fail($"Prerequisites would form a cycle: {string.Join(" -> ", cycle)}");
        }

        // --- Step 5: Free the sort order slots the request is about to claim. ---
        Technology[] movedTechnologies = [.. plan
            .Select(item => (Entity: existingTechnologies.GetValueOrDefault(item.Dto.Code), item.SortOrder))
            .Where(move => move.Entity is not null && move.Entity.SortOrder != move.SortOrder)
            .Select(move => move.Entity!)];

        // Only a re-order needs the extra round trip and the transaction that makes it safe, and most requests are not one.
        await using IDbContextTransaction? reorderTransaction = movedTechnologies.Length == 0
            ? null
            : await context.Database.BeginTransactionAsync(cancellationToken);

        if (movedTechnologies.Length > 0)
        {
            foreach (Technology technology in movedTechnologies)
            {
                technology.SortOrder = -technology.Id;
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        // --- Step 6: Upsert the technologies themselves. ---
        foreach (TechnologyPlan item in plan)
        {
            if (!existingTechnologies.TryGetValue(item.Dto.Code, out Technology? entity))
            {
                entity = new Technology
                {
                    Code = item.Dto.Code,
                    DisplayName = item.Dto.DisplayName,
                    Description = item.Dto.Description,
                    IconPath = item.Dto.IconPath ?? string.Empty,
                    Era = item.Dto.Era,
                    SortOrder = item.SortOrder
                };

                context.Technologies.Add(entity);
                existingTechnologies[item.Dto.Code] = entity;
            }
            else
            {
                entity.DisplayName = item.Dto.DisplayName;
                entity.Era = item.Dto.Era;
                entity.SortOrder = item.SortOrder;

                // IconPath and Description are only overwritten when supplied, to allow partial updates.
                if (item.Dto.IconPath is not null)
                {
                    entity.IconPath = item.Dto.IconPath;
                }

                if (item.Dto.Description is not null)
                {
                    entity.Description = item.Dto.Description;
                }
            }

            entity.TreeColumn = item.Dto.TreeColumn;
            entity.TreeRow = item.Dto.TreeRow;
            entity.DirectedRequired = item.Dto.DirectedRequired;
            entity.ExperienceRequired = item.Dto.ExperienceRequired;
            entity.DiffusionRequired = item.Dto.DiffusionRequired;
        }

        // --- Step 7: Replace the child collections by keyed upsert. ---
        int[] touchedTechnologyIds = [.. plan
            .Select(item => existingTechnologies[item.Dto.Code].Id)
            .Where(id => id != 0)];

        await SyncAcquisitionCostsAsync(plan, existingTechnologies, lookups, touchedTechnologyIds, cancellationToken);
        await SyncGrantsAsync(plan, existingTechnologies, lookups, touchedTechnologyIds, cancellationToken);
        await SyncYieldModifierGrantsAsync(plan, existingTechnologies, touchedTechnologyIds, cancellationToken);
        await SyncMapResourceYieldGrantsAsync(plan, existingTechnologies, lookups, touchedTechnologyIds, cancellationToken);
        await SyncMapResourceUnlockGrantsAsync(plan, existingTechnologies, lookups, touchedTechnologyIds, cancellationToken);
        await SyncMapResourceDiscoveryGrantsAsync(plan, existingTechnologies, lookups, touchedTechnologyIds, cancellationToken);
        await SyncOfficerRankGrantsAsync(plan, existingTechnologies, touchedTechnologyIds, cancellationToken);
        await SyncExperienceTypesAsync(plan, existingTechnologies, lookups, touchedTechnologyIds, cancellationToken);
        await SyncRequirementsAsync(plan, existingTechnologies, touchedTechnologyIds, cancellationToken);
        await SyncPrerequisitesAsync(plan, existingTechnologies, referencedTechnologies, touchedTechnologyIds, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        if (reorderTransaction is not null)
        {
            await reorderTransaction.CommitAsync(cancellationToken);
        }

        logger.LogInformation(
            "Upserted {TechnologyCount} technologies, {CostCount} acquisition costs, {PrerequisiteCount} prerequisites, {RequirementCount} requirements, {GrantCount} grants, "
            + "{ModifierGrantCount} modifier grants, {MapResourceYieldGrantCount} MapResource yield grants, {MapResourceUnlockGrantCount} MapResource unlocks, "
            + "{MapResourceDiscoveryGrantCount} MapResource discovery grants, {RankGrantCount} officer rank grants, {ExperienceCount} experience mappings.",
            plan.Length,
            plan.Sum(item => item.Dto.AcquisitionCosts.Count),
            plan.Sum(item => item.Dto.Prerequisites.Count),
            plan.Sum(item => item.Dto.Requirements.Count),
            plan.Sum(item => item.Dto.Grants.Count),
            plan.Sum(item => item.Dto.YieldModifierGrants.Count),
            plan.Sum(item => item.Dto.MapResourceYieldGrants.Count),
            plan.Sum(item => item.Dto.MapResourceUnlockGrants.Count),
            plan.Sum(item => item.Dto.MapResourceDiscoveryGrants.Count),
            plan.Sum(item => item.Dto.OfficerRankGrants.Count),
            plan.Sum(item => item.Dto.ExperienceTypeCodes.Count));

        return SuccessNoContent();
    }

    /// <summary>
    /// Checks everything that can be judged from the request alone, before any database work.
    /// </summary>
    private static void ValidateShape(TechnologyPlan[] plan, List<string> errors)
    {
        string[] blankCodes = [.. plan
            .Where(item => string.IsNullOrWhiteSpace(item.Dto.Code))
            .Select(item => item.Dto.DisplayName)];

        if (blankCodes.Length > 0)
        {
            errors.Add($"Technology code is required, and is missing for: {string.Join(", ", blankCodes)}");
        }

        string[] duplicateCodes = [.. plan
            .GroupBy(item => item.Dto.Code, _CODE_COMPARER)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)];

        if (duplicateCodes.Length > 0)
        {
            errors.Add($"Duplicate technology code(s): {string.Join(", ", duplicateCodes)}");
        }

        string[] duplicateDisplayNames = [.. plan
            .GroupBy(item => item.Dto.DisplayName)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)];

        if (duplicateDisplayNames.Length > 0)
        {
            errors.Add($"Duplicate technology display name(s): {string.Join(", ", duplicateDisplayNames)}");
        }

        string[] duplicateEraOrders = [.. plan
            .GroupBy(item => new { item.Dto.Era, item.SortOrder })
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key.Era} {group.Key.SortOrder}")];

        if (duplicateEraOrders.Length > 0)
        {
            errors.Add($"Duplicate era and sort order combination(s): {string.Join(", ", duplicateEraOrders)}");
        }

        // A re-order parks a moving row at the negative of its id, so an authored value in that range could be claimed by two rows at once.
        string[] nonPositiveSortOrders = [.. plan
            .Where(item => item.SortOrder < 1)
            .Select(item => item.Dto.Code)];

        if (nonPositiveSortOrders.Length > 0)
        {
            errors.Add($"Technology sort order must be 1 or greater: {string.Join(", ", nonPositiveSortOrders)}");
        }

        // Mirrors CK_Technology_AtLeastOneBucket. Caught here so the message names the technology rather than surfacing as a constraint violation.
        string[] bucketlessCodes = [.. plan
            .Where(item => item.Dto.DirectedRequired is null
                && item.Dto.ExperienceRequired is null
                && item.Dto.DiffusionRequired is null)
            .Select(item => item.Dto.Code)];

        if (bucketlessCodes.Length > 0)
        {
            errors.Add($"Technology must require at least one research bucket: {string.Join(", ", bucketlessCodes)}");
        }

        string[] nonPositiveBuckets = [.. plan
            .Where(item => item.Dto.DirectedRequired <= 0 || item.Dto.ExperienceRequired <= 0 || item.Dto.DiffusionRequired <= 0)
            .Select(item => item.Dto.Code)];

        if (nonPositiveBuckets.Length > 0)
        {
            errors.Add($"A bucket requirement must be greater than zero where it is used, or null where it is not: {string.Join(", ", nonPositiveBuckets)}");
        }

        // An experience requirement with no sources could never be filled, and sources on a technology with no experience bucket have nowhere to go. Both
        // are authoring mistakes rather than states worth supporting.
        string[] unsourcedExperience = [.. plan
            .Where(item => item.Dto.ExperienceRequired is not null && item.Dto.ExperienceTypeCodes.Count == 0)
            .Select(item => item.Dto.Code)];

        if (unsourcedExperience.Length > 0)
        {
            errors.Add($"Technology requires experience but names no experience types to earn it: {string.Join(", ", unsourcedExperience)}");
        }

        string[] strandedExperience = [.. plan
            .Where(item => item.Dto.ExperienceRequired is null && item.Dto.ExperienceTypeCodes.Count > 0)
            .Select(item => item.Dto.Code)];

        if (strandedExperience.Length > 0)
        {
            errors.Add($"Technology names experience types but has no experience requirement to spend them on: {string.Join(", ", strandedExperience)}");
        }

        string[] nonPositiveQuantities = [.. plan
            .Where(item => item.Dto.AcquisitionCosts.Any(cost => cost.Quantity <= 0))
            .Select(item => item.Dto.Code)];

        if (nonPositiveQuantities.Length > 0)
        {
            errors.Add($"Acquisition cost quantities must be greater than zero: {string.Join(", ", nonPositiveQuantities)}");
        }

        // Caught before the database, because a composite primary key violation names the key rather than the technology.
        string[] duplicateCosts = [.. plan
            .Where(item => item.Dto.AcquisitionCosts
                .GroupBy(cost => cost.AssetCode, _CODE_COMPARER)
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicateCosts.Length > 0)
        {
            errors.Add($"Technology names the same cost Asset more than once: {string.Join(", ", duplicateCosts)}");
        }

        string[] duplicatePrerequisites = [.. plan
            .Where(item => item.Dto.Prerequisites
                .GroupBy(prerequisite => prerequisite.PrerequisiteTechnologyCode, _CODE_COMPARER)
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicatePrerequisites.Length > 0)
        {
            errors.Add($"Technology names the same prerequisite more than once: {string.Join(", ", duplicatePrerequisites)}");
        }

        string[] duplicateGrants = [.. plan
            .Where(item => item.Dto.Grants
                .GroupBy(grant => new { grant.TargetType, TargetCode = grant.TargetCode.ToUpperInvariant() })
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicateGrants.Length > 0)
        {
            errors.Add($"Technology grants the same target more than once: {string.Join(", ", duplicateGrants)}");
        }

        string[] duplicateModifierGrants = [.. plan
            .Where(item => item.Dto.YieldModifierGrants
                .GroupBy(grant => new { grant.Resource, grant.BiomeTypeId })
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicateModifierGrants.Length > 0)
        {
            errors.Add($"Technology grants a modifier to the same resource and biome more than once: {string.Join(", ", duplicateModifierGrants)}");
        }

        // Mirrors CK_TechnologyYieldModifierGrant_HasValue. A grant with neither part changes nothing and still uses up the Technology's one row for that resource and biome.
        string[] valuelessModifierGrants = [.. plan
            .Where(item => item.Dto.YieldModifierGrants.Any(grant => grant.FlatValue == 0 && grant.PercentValue == 0))
            .Select(item => item.Dto.Code)];

        if (valuelessModifierGrants.Length > 0)
        {
            errors.Add($"Technology grants a modifier with neither a flat nor a percentage part: {string.Join(", ", valuelessModifierGrants)}");
        }

        string[] duplicateMapResourceYieldGrants = [.. plan
            .Where(item => item.Dto.MapResourceYieldGrants
                .GroupBy(grant => new { TypeCode = grant.MapResourceTypeCode.ToUpperInvariant(), grant.BiomeTypeId, grant.CampaignMapGeographyTypeId })
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicateMapResourceYieldGrants.Length > 0)
        {
            errors.Add($"Technology grants a yield bonus to the same MapResourceType, biome and geography more than once: {string.Join(", ", duplicateMapResourceYieldGrants)}");
        }

        // Mirrors CK_TechnologyMapResourceYieldGrant_MaximumBonus.
        string[] worthlessMapResourceYieldGrants = [.. plan
            .Where(item => item.Dto.MapResourceYieldGrants.Any(grant => grant.MaximumBonusPercent <= 0))
            .Select(item => item.Dto.Code)];

        if (worthlessMapResourceYieldGrants.Length > 0)
        {
            errors.Add($"Technology grants a MapResource yield bonus that is not above 0: {string.Join(", ", worthlessMapResourceYieldGrants)}");
        }

        string[] duplicateMapResourceUnlocks = [.. plan
            .Where(item => item.Dto.MapResourceUnlockGrants
                .GroupBy(grant => new { TypeCode = grant.MapResourceTypeCode.ToUpperInvariant(), grant.LayerNumber })
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicateMapResourceUnlocks.Length > 0)
        {
            errors.Add($"Technology unlocks the same MapResourceType or layer more than once: {string.Join(", ", duplicateMapResourceUnlocks)}");
        }

        // Mirrors CK_TechnologyMapResourceDiscoveryGrant_OneTarget.
        string[] mistargetedDiscoveryGrants = [.. plan
            .Where(item => item.Dto.MapResourceDiscoveryGrants.Any(grant => grant.MapResourceTypeCode is null == grant.MapResourceCategoryCode is null))
            .Select(item => item.Dto.Code)];

        if (mistargetedDiscoveryGrants.Length > 0)
        {
            errors.Add($"Technology changes Discovery Likelihood without naming exactly one of a MapResourceType and a category: {string.Join(", ", mistargetedDiscoveryGrants)}");
        }

        // Mirrors CK_TechnologyMapResourceDiscoveryGrant_HasValue.
        string[] valuelessDiscoveryGrants = [.. plan
            .Where(item => item.Dto.MapResourceDiscoveryGrants.Any(grant => grant.FlatValue == 0 && grant.PercentValue == 0))
            .Select(item => item.Dto.Code)];

        if (valuelessDiscoveryGrants.Length > 0)
        {
            errors.Add($"Technology changes Discovery Likelihood with neither a flat nor a percentage part: {string.Join(", ", valuelessDiscoveryGrants)}");
        }

        string[] duplicateDiscoveryGrants = [.. plan
            .Where(item => item.Dto.MapResourceDiscoveryGrants
                .GroupBy(grant => new { TypeCode = grant.MapResourceTypeCode?.ToUpperInvariant(), CategoryCode = grant.MapResourceCategoryCode?.ToUpperInvariant() })
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicateDiscoveryGrants.Length > 0)
        {
            errors.Add($"Technology changes the Discovery Likelihood of the same MapResourceType or category more than once: {string.Join(", ", duplicateDiscoveryGrants)}");
        }

        // The API accepts any number for an enum, and the reconcile throws on a kind it cannot count.
        string[] undefinedRequirementKinds = [.. plan
            .Where(item => item.Dto.Requirements.Any(requirement => !Enum.IsDefined(requirement.Kind)))
            .Select(item => item.Dto.Code)];

        if (undefinedRequirementKinds.Length > 0)
        {
            errors.Add($"Technology requirement has an unknown kind: {string.Join(", ", undefinedRequirementKinds)}");
        }

        // Mirrors CK_TechnologyRequirement_RequiredCount.
        string[] countlessRequirements = [.. plan
            .Where(item => item.Dto.Requirements.Any(requirement => requirement.RequiredCount < 1))
            .Select(item => item.Dto.Code)];

        if (countlessRequirements.Length > 0)
        {
            errors.Add($"Technology requirement must need at least 1 of what it counts: {string.Join(", ", countlessRequirements)}");
        }

        string[] duplicateRequirements = [.. plan
            .Where(item => item.Dto.Requirements
                .GroupBy(requirement => new { requirement.Kind, requirement.BiomeTypeId, requirement.CampaignMapGeographyTypeId })
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicateRequirements.Length > 0)
        {
            errors.Add($"Technology names the same requirement more than once: {string.Join(", ", duplicateRequirements)}");
        }

        // A grant outside these bounds would be accepted and then unlock nothing, because the Player has no rank row for it to write to.
        string[] unseededRankDomains = [.. plan
            .SelectMany(item => item.Dto.OfficerRankGrants
                .Where(grant => !MilitaryOrganisationDefaults.SeededDomains.Contains(grant.MovementDomain))
                .Select(grant => $"{item.Dto.Code} ({grant.MovementDomain})"))
            .Distinct()];

        if (unseededRankDomains.Length > 0)
        {
            errors.Add($"Technology grants an officer rank in a domain the game does not seed ranks for: {string.Join(", ", unseededRankDomains)}");
        }

        string[] outOfRangeRankLevels = [.. plan
            .Where(item => item.Dto.OfficerRankGrants.Any(grant => grant.Level < 1 || grant.Level > PlayerOfficerRank.MAX_LEVEL))
            .Select(item => item.Dto.Code)];

        if (outOfRangeRankLevels.Length > 0)
        {
            errors.Add($"Technology grants an officer rank level outside 1 to {PlayerOfficerRank.MAX_LEVEL}: {string.Join(", ", outOfRangeRankLevels)}");
        }

        string[] duplicateRankGrants = [.. plan
            .Where(item => item.Dto.OfficerRankGrants
                .GroupBy(grant => new { grant.MovementDomain, grant.Level })
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicateRankGrants.Length > 0)
        {
            errors.Add($"Technology grants the same officer rank level more than once: {string.Join(", ", duplicateRankGrants)}");
        }

        string[] duplicateExperienceTypes = [.. plan
            .Where(item => item.Dto.ExperienceTypeCodes
                .GroupBy(code => code, _CODE_COMPARER)
                .Any(group => group.Count() > 1))
            .Select(item => item.Dto.Code)];

        if (duplicateExperienceTypes.Length > 0)
        {
            errors.Add($"Technology names the same experience type more than once: {string.Join(", ", duplicateExperienceTypes)}");
        }

        // Mirrors CK_TechnologyPrerequisite_NotSelf. A self-edge is a cycle of length one, and caught here it names the technology.
        string[] selfPrerequisites = [.. plan
            .Where(item => item.Dto.Prerequisites.Any(prerequisite => _CODE_COMPARER.Equals(prerequisite.PrerequisiteTechnologyCode, item.Dto.Code)))
            .Select(item => item.Dto.Code)];

        if (selfPrerequisites.Length > 0)
        {
            errors.Add($"Technology cannot be its own prerequisite: {string.Join(", ", selfPrerequisites)}");
        }
    }

    /// <summary>
    /// Checks that every code the request points at resolves to something.
    /// </summary>
    /// <remarks>
    /// This is the only guard a grant target gets: <c>TechnologyGrant.TargetId</c> carries no foreign key, because it points at a different table for each
    /// target type.
    /// </remarks>
    private static void ValidateReferences(
        TechnologyPlan[] plan,
        HashSet<string> knownTechnologyCodes,
        ReferenceLookups lookups,
        List<string> errors)
    {
        string[] unknownPrerequisites = [.. plan
            .SelectMany(item => item.Dto.Prerequisites)
            .Select(prerequisite => prerequisite.PrerequisiteTechnologyCode)
            .Where(code => !knownTechnologyCodes.Contains(code))
            .Distinct()];

        if (unknownPrerequisites.Length > 0)
        {
            errors.Add($"Unknown prerequisite technology code(s): {string.Join(", ", unknownPrerequisites)}");
        }

        string[] unknownAssets = [.. plan
            .SelectMany(item => item.Dto.AcquisitionCosts)
            .Select(cost => cost.AssetCode)
            .Where(code => !lookups.Assets.ContainsKey(code))
            .Distinct()];

        if (unknownAssets.Length > 0)
        {
            errors.Add($"Unknown cost Asset code(s): {string.Join(", ", unknownAssets)}. The Assets catalogue must be seeded first.");
        }

        // A grant naming a biome with no base for its resource could never do anything: YieldValueCalculator leaves a null base null whatever the modifiers say. An
        // all-biomes grant is exempt, because it is necessarily inert wherever the resource is absent and that is correct rather than an authoring mistake.
        string[] baselessModifierGrants = [.. plan
            .SelectMany(item => item.Dto.YieldModifierGrants)
            .Where(grant => grant.BiomeTypeId is not null && !lookups.HasYieldBase(grant.BiomeTypeId.Value, grant.Resource))
            .Select(grant => $"{grant.BiomeTypeId}/{grant.Resource}")
            .Distinct()];

        if (baselessModifierGrants.Length > 0)
        {
            errors.Add(
                $"Modifier grant(s) name a biome with no base value for the resource: {string.Join(", ", baselessModifierGrants)}. "
                + "No modifier can raise a null base, so the Biomes catalogue must be seeded first and the biome must have a base for that resource.");
        }

        UpsertTechnologyMapResourceYieldGrantDto[] mapResourceYieldGrants = [.. plan.SelectMany(item => item.Dto.MapResourceYieldGrants)];

        string[] unknownYieldBonusTypes = [.. mapResourceYieldGrants
            .Select(grant => grant.MapResourceTypeCode)
            .Where(code => !lookups.YieldBonusTypes.ContainsKey(code))
            .Distinct()];

        if (unknownYieldBonusTypes.Length > 0)
        {
            errors.Add($"Unknown MapResourceType code(s) in a yield bonus: {string.Join(", ", unknownYieldBonusTypes)}. The MapResourceTypes catalogue must be seeded first.");
        }

        // The harvest gives neither of these a bonus, so the grant would be stored and never do anything.
        string[] unharvestedYieldBonusTypes = [.. mapResourceYieldGrants
            .Select(grant => grant.MapResourceTypeCode)
            .Where(code => lookups.YieldBonusTypes.TryGetValue(code, out YieldBonusType? type) && !type.CanHaveBonus)
            .Distinct()];

        if (unharvestedYieldBonusTypes.Length > 0)
        {
            errors.Add($"Yield bonus(es) name a MapResourceType that gets none, being a Distribution or not harvested by Settlements: {string.Join(", ", unharvestedYieldBonusTypes)}");
        }

        string[] uninhabitableYieldBonuses = [.. mapResourceYieldGrants
            .Where(grant => lookups.YieldBonusTypes.TryGetValue(grant.MapResourceTypeCode, out YieldBonusType? type)
                         && !type.HasHabitat(grant.BiomeTypeId, grant.CampaignMapGeographyTypeId))
            .Select(grant => $"{grant.MapResourceTypeCode} on {grant.BiomeTypeId?.ToString() ?? "any biome"}/{grant.CampaignMapGeographyTypeId?.ToString() ?? "any geography"}")
            .Distinct()];

        if (uninhabitableYieldBonuses.Length > 0)
        {
            errors.Add($"Yield bonus(es) name terrain the MapResourceType has no habitat on: {string.Join(", ", uninhabitableYieldBonuses)}");
        }

        string[] unknownDiscoveryTypes = [.. DiscoveryTypeCodesIn(plan).Where(code => !lookups.DiscoveryTypes.ContainsKey(code))];

        if (unknownDiscoveryTypes.Length > 0)
        {
            errors.Add($"Unknown MapResourceType code(s) in an unlock or likelihood grant: {string.Join(", ", unknownDiscoveryTypes)}. The MapResourceTypes catalogue must be seeded first.");
        }

        string[] unknownCategories = [.. MapResourceCategoryCodesIn(plan).Where(code => !lookups.MapResourceCategories.ContainsKey(code))];

        if (unknownCategories.Length > 0)
        {
            errors.Add($"Unknown MapResourceCategory code(s) in a likelihood grant: {string.Join(", ", unknownCategories)}. The MapResourceTypes catalogue must be seeded first.");
        }

        string[] needlessUnlocks = [.. plan
            .SelectMany(item => item.Dto.MapResourceUnlockGrants)
            .Where(grant => lookups.DiscoveryTypes.TryGetValue(grant.MapResourceTypeCode, out DiscoveryType? type) && !type.HasLock(grant.LayerNumber))
            .Select(grant => grant.LayerNumber is null ? grant.MapResourceTypeCode : $"{grant.MapResourceTypeCode} layer {grant.LayerNumber}")
            .Distinct()];

        if (needlessUnlocks.Length > 0)
        {
            errors.Add($"Unlock(s) name a MapResourceType or layer that is not locked until technology: {string.Join(", ", needlessUnlocks)}");
        }

        string[] unrolledLikelihoods = [.. plan
            .SelectMany(item => item.Dto.MapResourceDiscoveryGrants)
            .Where(grant => grant.MapResourceTypeCode is not null && lookups.DiscoveryTypes.TryGetValue(grant.MapResourceTypeCode, out DiscoveryType? type) && !type.IsEverRolledFor)
            .Select(grant => grant.MapResourceTypeCode!)
            .Distinct()];

        if (unrolledLikelihoods.Length > 0)
        {
            errors.Add($"Likelihood grant(s) name a MapResourceType that is always found on sight: {string.Join(", ", unrolledLikelihoods)}");
        }

        string[] unknownRequirementBiomes = [.. plan
            .SelectMany(item => item.Dto.Requirements)
            .Where(requirement => requirement.BiomeTypeId is not null && !lookups.RequirementBiomes.Contains(requirement.BiomeTypeId.Value))
            .Select(requirement => requirement.BiomeTypeId!.Value.ToString())
            .Distinct()];

        if (unknownRequirementBiomes.Length > 0)
        {
            errors.Add($"Unknown requirement biome(s): {string.Join(", ", unknownRequirementBiomes)}. The Biomes catalogue must be seeded first.");
        }

        string[] unknownRequirementGeographies = [.. plan
            .SelectMany(item => item.Dto.Requirements)
            .Where(requirement => requirement.CampaignMapGeographyTypeId is not null
                               && !lookups.RequirementGeographies.Contains(requirement.CampaignMapGeographyTypeId.Value))
            .Select(requirement => requirement.CampaignMapGeographyTypeId!.Value.ToString())
            .Distinct()];

        if (unknownRequirementGeographies.Length > 0)
        {
            errors.Add($"Unknown requirement geography(s): {string.Join(", ", unknownRequirementGeographies)}. The Geographies catalogue must be seeded first.");
        }

        string[] unknownExperienceTypes = [.. plan
            .SelectMany(item => item.Dto.ExperienceTypeCodes)
            .Where(code => !lookups.ExperienceTypes.ContainsKey(code))
            .Distinct()];

        if (unknownExperienceTypes.Length > 0)
        {
            errors.Add($"Unknown experience type code(s): {string.Join(", ", unknownExperienceTypes)}. The experience types must be seeded first.");
        }

        string[] unknownGrantTargets = [.. plan
            .SelectMany(item => item.Dto.Grants)
            .Where(grant => lookups.ResolveGrantTarget(grant.TargetType, grant.TargetCode) is null)
            .Select(grant => $"{grant.TargetType} '{grant.TargetCode}'")
            .Distinct()];

        if (unknownGrantTargets.Length > 0)
        {
            errors.Add($"Unknown grant target(s): {string.Join(", ", unknownGrantTargets)}. The catalogue each one belongs to must be seeded first.");
        }
    }

    /// <summary>
    /// Loads the catalogues a grant, cost or experience mapping can point at, narrowed to the codes the request actually names.
    /// </summary>
    private async Task<ReferenceLookups> LoadReferenceLookupsAsync(TechnologyPlan[] plan, CancellationToken cancellationToken)
    {
        string[] assetCodes = [.. plan
            .SelectMany(item => item.Dto.AcquisitionCosts)
            .Select(cost => cost.AssetCode)
            .Concat(GrantCodesFor(plan, TechnologyGrantTargetType.Asset))
            .Distinct()];

        string[] metaCategoryCodes = [.. GrantCodesFor(plan, TechnologyGrantTargetType.AssetMetaCategory)];
        string[] componentCodes = [.. GrantCodesFor(plan, TechnologyGrantTargetType.UnitComponent)];
        string[] templateCodes = [.. GrantCodesFor(plan, TechnologyGrantTargetType.UnitTemplate)];
        string[] mapResourceTypeCodes = [.. GrantCodesFor(plan, TechnologyGrantTargetType.MapResourceType)];

        string[] yieldBonusTypeCodes = [.. plan
            .SelectMany(item => item.Dto.MapResourceYieldGrants)
            .Select(grant => grant.MapResourceTypeCode)
            .Distinct()];

        string[] discoveryTypeCodes = DiscoveryTypeCodesIn(plan);
        string[] mapResourceCategoryCodes = MapResourceCategoryCodesIn(plan);

        string[] experienceTypeCodes = [.. plan
            .SelectMany(item => item.Dto.ExperienceTypeCodes)
            .Distinct()];

        BiomeType[] grantedBiomeTypes = [.. plan
            .SelectMany(item => item.Dto.YieldModifierGrants)
            .Where(grant => grant.BiomeTypeId is not null)
            .Select(grant => grant.BiomeTypeId!.Value)
            .Distinct()];

        BiomeType[] requirementBiomes = [.. plan
            .SelectMany(item => item.Dto.Requirements)
            .Where(requirement => requirement.BiomeTypeId is not null)
            .Select(requirement => requirement.BiomeTypeId!.Value)
            .Distinct()];

        CampaignMapGeographyType[] requirementGeographies = [.. plan
            .SelectMany(item => item.Dto.Requirements)
            .Where(requirement => requirement.CampaignMapGeographyTypeId is not null)
            .Select(requirement => requirement.CampaignMapGeographyTypeId!.Value)
            .Distinct()];

        var assets = assetCodes.Length == 0
            ? []
            : await context.Assets
                .Where(asset => assetCodes.Contains(asset.Code))
                .Select(asset => new { asset.Code, asset.Id })
                .ToListAsync(cancellationToken);

        return new ReferenceLookups(
            Assets: assets.ToDictionary(asset => asset.Code, asset => asset.Id, _CODE_COMPARER),
            AssetMetaCategories: metaCategoryCodes.Length == 0
                ? []
                : await context.AssetMetaCategories
                    .Where(metaCategory => metaCategoryCodes.Contains(metaCategory.Code))
                    .ToDictionaryAsync(metaCategory => metaCategory.Code, metaCategory => metaCategory.Id, _CODE_COMPARER, cancellationToken),
            UnitComponents: componentCodes.Length == 0
                ? []
                : await context.UnitComponents
                    .Where(component => componentCodes.Contains(component.Code))
                    .ToDictionaryAsync(component => component.Code, component => component.Id, _CODE_COMPARER, cancellationToken),
            // UnitTemplate.Code is nullable, so a template without one simply cannot be named here.
            UnitTemplates: templateCodes.Length == 0
                ? []
                : await context.UnitTemplates
                    .Where(template => template.Code != null && templateCodes.Contains(template.Code))
                    .ToDictionaryAsync(template => template.Code!, template => template.Id, _CODE_COMPARER, cancellationToken),
            MapResourceTypes: mapResourceTypeCodes.Length == 0
                ? []
                : await context.MapResourceTypes
                    .Where(mapResourceType => mapResourceTypeCodes.Contains(mapResourceType.Code))
                    .ToDictionaryAsync(mapResourceType => mapResourceType.Code, mapResourceType => mapResourceType.Id, _CODE_COMPARER, cancellationToken),
            YieldBonusTypes: yieldBonusTypeCodes.Length == 0
                ? []
                : (await context.MapResourceTypes
                    .AsNoTracking()
                    .Include(mapResourceType => mapResourceType.Habitats)
                    .Where(mapResourceType => yieldBonusTypeCodes.Contains(mapResourceType.Code))
                    .ToListAsync(cancellationToken))
                    .ToDictionary(
                        mapResourceType => mapResourceType.Code,
                        mapResourceType => new YieldBonusType(
                            mapResourceType.Id,
                            CanHaveBonus: mapResourceType.IsRenewable
                                && !mapResourceType.IsDistribution
                                && ExtractionRateCalculator.BASE_STRIP_RATES.ContainsKey(mapResourceType.ExtractionMethod),
                            [.. mapResourceType.Habitats.Select(habitat => new HabitatScope(habitat.BiomeTypeId, habitat.CampaignMapGeographyTypeId))]),
                        _CODE_COMPARER),
            DiscoveryTypes: discoveryTypeCodes.Length == 0
                ? []
                : (await context.MapResourceTypes
                    .AsNoTracking()
                    .Include(mapResourceType => mapResourceType.Layers)
                    .Where(mapResourceType => discoveryTypeCodes.Contains(mapResourceType.Code))
                    .ToListAsync(cancellationToken))
                    .ToDictionary(
                        mapResourceType => mapResourceType.Code,
                        mapResourceType => new DiscoveryType(
                            mapResourceType.Id,
                            mapResourceType.IsLockedUntilTechnology,
                            mapResourceType.IsFoundOnSight,
                            mapResourceType.Layers.ToDictionary(layer => layer.LayerNumber, layer => layer.IsLockedUntilTechnology)),
                        _CODE_COMPARER),
            MapResourceCategories: mapResourceCategoryCodes.Length == 0
                ? []
                : await context.MapResourceCategories
                    .Where(category => mapResourceCategoryCodes.Contains(category.Code))
                    .ToDictionaryAsync(category => category.Code, category => category.Id, _CODE_COMPARER, cancellationToken),
            ExperienceTypes: experienceTypeCodes.Length == 0
                ? []
                : await context.ExperienceTypes
                    .Where(experienceType => experienceTypeCodes.Contains(experienceType.Code))
                    .ToDictionaryAsync(experienceType => experienceType.Code, experienceType => experienceType.Id, _CODE_COMPARER, cancellationToken),
            // Which (biome, resource) pairs actually have a base, so a grant against a null one can be rejected rather than stored as a permanent no-op. A biome missing from
            // the catalogue contributes no pairs, which is the same answer: the grant cannot work.
            YieldBases: grantedBiomeTypes.Length == 0
                ? []
                : [.. (await context.CampaignBiomes
                        .Where(biome => grantedBiomeTypes.Contains(biome.BiomeTypeId))
                        .Select(biome => new BiomeBases(
                            biome.BiomeTypeId,
                            biome.BaseForageValue,
                            biome.BaseHuntValue,
                            biome.BaseFishValue,
                            biome.BaseFodderValue,
                            biome.BaseWoodValue,
                            biome.BaseStoneValue,
                            biome.BaseBoneValue,
                            biome.BaseRiverFishValue))
                        .ToListAsync(cancellationToken))
                    .SelectMany(BasePairsFor)],
            RequirementBiomes: requirementBiomes.Length == 0
                ? []
                : await context.CampaignBiomes
                    .Where(biome => requirementBiomes.Contains(biome.BiomeTypeId))
                    .Select(biome => biome.BiomeTypeId)
                    .ToHashSetAsync(cancellationToken),
            RequirementGeographies: requirementGeographies.Length == 0
                ? []
                : await context.CampaignGeographies
                    .Where(geography => requirementGeographies.Contains(geography.CampaignMapGeographyTypeId))
                    .Select(geography => geography.CampaignMapGeographyTypeId)
                    .ToHashSetAsync(cancellationToken));
    }

    /// <summary>
    /// The (biome, resource) pairs one biome has a base value for.
    /// </summary>
    private static IEnumerable<(BiomeType Biome, TileResource Resource)> BasePairsFor(BiomeBases biome)
    {
        (TileResource Resource, long? BaseValue)[] bases =
        [
            (TileResource.Forage, biome.Forage),
            (TileResource.Hunt, biome.Hunt),
            (TileResource.Fish, biome.Fish),
            (TileResource.Fodder, biome.Fodder),
            (TileResource.Wood, biome.Wood),
            (TileResource.Stone, biome.Stone),
            (TileResource.Bone, biome.Bone),
            (TileResource.RiverFish, biome.RiverFish)
        ];

        return bases
            .Where(entry => entry.BaseValue is not null)
            .Select(entry => (biome.BiomeTypeId, entry.Resource));
    }

    /// <summary>
    /// One biome's base yields, or <see langword="null"/> for each it does not have.
    /// </summary>
    private sealed record BiomeBases(BiomeType BiomeTypeId, long? Forage, long? Hunt, long? Fish, long? Fodder, long? Wood, long? Stone, long? Bone, long? RiverFish);

    private static IEnumerable<string> GrantCodesFor(TechnologyPlan[] plan, TechnologyGrantTargetType targetType)
    {
        return plan
            .SelectMany(item => item.Dto.Grants)
            .Where(grant => grant.TargetType == targetType)
            .Select(grant => grant.TargetCode)
            .Distinct();
    }

    private static string[] DiscoveryTypeCodesIn(TechnologyPlan[] plan)
    {
        return [.. plan
            .SelectMany(item => item.Dto.MapResourceUnlockGrants.Select(grant => grant.MapResourceTypeCode)
                .Concat(item.Dto.MapResourceDiscoveryGrants.Select(grant => grant.MapResourceTypeCode).OfType<string>()))
            .Distinct()];
    }

    private static string[] MapResourceCategoryCodesIn(TechnologyPlan[] plan)
    {
        return [.. plan
            .SelectMany(item => item.Dto.MapResourceDiscoveryGrants)
            .Select(grant => grant.MapResourceCategoryCode)
            .OfType<string>()
            .Distinct()];
    }

    /// <summary>
    /// Walks the prerequisite graph as it will be once the request is applied, and returns the technologies left in a cycle.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Kahn's algorithm: repeatedly take the nodes with no unmet prerequisites. Anything still standing when nothing more can be taken is in, or downstream
    /// of, a cycle - which is exactly what has to be rejected, since both are unreachable.
    /// </para>
    /// <para>
    /// Worked in code-space rather than on ids, because a technology created by this same request has no id yet. The graph is the existing edges of every
    /// technology the request does <i>not</i> mention, plus the request's own edges - the request replaces a technology's prerequisites rather than adding
    /// to them.
    /// </para>
    /// </remarks>
    private async Task<string[]> FindPrerequisiteCycleAsync(TechnologyPlan[] plan, CancellationToken cancellationToken)
    {
        HashSet<string> replacedCodes = plan.Select(item => item.Dto.Code).ToHashSet(_CODE_COMPARER);

        // The whole edge table, as codes. It is small - a few hundred technologies with a handful of edges each - and the alternative is resolving ids
        // against codes twice over.
        var storedEdges = await context.TechnologyPrerequisites
            .Select(prerequisite => new
            {
                TechnologyCode = prerequisite.Technology.Code,
                PrerequisiteCode = prerequisite.PrerequisiteTechnology.Code
            })
            .ToArrayAsync(cancellationToken);

        Dictionary<string, HashSet<string>> prerequisitesByCode = new(_CODE_COMPARER);

        foreach (var edge in storedEdges.Where(edge => !replacedCodes.Contains(edge.TechnologyCode)))
        {
            AddEdge(prerequisitesByCode, edge.TechnologyCode, edge.PrerequisiteCode);
        }

        foreach (TechnologyPlan item in plan)
        {
            // Seed the node even with no prerequisites, so a technology the request clears is still counted.
            if (!prerequisitesByCode.ContainsKey(item.Dto.Code))
            {
                prerequisitesByCode[item.Dto.Code] = [];
            }

            foreach (UpsertTechnologyPrerequisiteDto prerequisite in item.Dto.Prerequisites)
            {
                AddEdge(prerequisitesByCode, item.Dto.Code, prerequisite.PrerequisiteTechnologyCode);
            }
        }

        HashSet<string> settled = new(_CODE_COMPARER);
        bool progressed = true;

        while (progressed)
        {
            progressed = false;

            foreach ((string code, HashSet<string> prerequisites) in prerequisitesByCode)
            {
                if (settled.Contains(code))
                {
                    continue;
                }

                // A prerequisite outside the graph is a technology with no prerequisites of its own, so it counts as settled.
                if (prerequisites.All(prerequisite => settled.Contains(prerequisite) || !prerequisitesByCode.ContainsKey(prerequisite)))
                {
                    settled.Add(code);
                    progressed = true;
                }
            }
        }

        return [.. prerequisitesByCode.Keys.Where(code => !settled.Contains(code)).Order()];
    }

    private static void AddEdge(Dictionary<string, HashSet<string>> prerequisitesByCode, string technologyCode, string prerequisiteCode)
    {
        if (!prerequisitesByCode.TryGetValue(technologyCode, out HashSet<string>? prerequisites))
        {
            prerequisites = [];
            prerequisitesByCode[technologyCode] = prerequisites;
        }

        prerequisites.Add(prerequisiteCode);
    }

    private async Task SyncAcquisitionCostsAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        ReferenceLookups lookups,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyAcquisitionCost> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyAcquisitionCosts
                .Where(cost => touchedTechnologyIds.Contains(cost.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            Dictionary<int, int> desired = item.Dto.AcquisitionCosts
                .ToDictionary(cost => lookups.Assets[cost.AssetCode], cost => cost.Quantity);

            List<TechnologyAcquisitionCost> current = [.. stored.Where(cost => cost.TechnologyId == technology.Id && technology.Id != 0)];

            context.TechnologyAcquisitionCosts.RemoveRange(current.Where(cost => !desired.ContainsKey(cost.AssetId)));

            foreach ((int assetId, int quantity) in desired)
            {
                TechnologyAcquisitionCost? existing = current.FirstOrDefault(cost => cost.AssetId == assetId);

                if (existing is null)
                {
                    // Linked through the navigation property so EF resolves the foreign key even for a technology inserted by this same save.
                    technology.AcquisitionCosts.Add(new TechnologyAcquisitionCost
                    {
                        AssetId = assetId,
                        Quantity = quantity
                    });
                }
                else
                {
                    existing.Quantity = quantity;
                }
            }
        }
    }

    private async Task SyncGrantsAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        ReferenceLookups lookups,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyGrant> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyGrants
                .Where(grant => touchedTechnologyIds.Contains(grant.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            Dictionary<(TechnologyGrantTargetType TargetType, int TargetId), TechnologyGrantEffect> desired = item.Dto.Grants
                .ToDictionary(
                    grant => (grant.TargetType, lookups.ResolveGrantTarget(grant.TargetType, grant.TargetCode)!.Value),
                    grant => grant.GrantEffect);

            List<TechnologyGrant> current = [.. stored.Where(grant => grant.TechnologyId == technology.Id && technology.Id != 0)];

            context.TechnologyGrants.RemoveRange(current.Where(grant => !desired.ContainsKey((grant.TargetType, grant.TargetId))));

            foreach (((TechnologyGrantTargetType targetType, int targetId), TechnologyGrantEffect effect) in desired)
            {
                TechnologyGrant? existing = current.FirstOrDefault(grant => grant.TargetType == targetType && grant.TargetId == targetId);

                if (existing is null)
                {
                    technology.Grants.Add(new TechnologyGrant
                    {
                        TargetType = targetType,
                        TargetId = targetId,
                        GrantEffect = effect
                    });
                }
                else
                {
                    existing.GrantEffect = effect;
                }
            }
        }
    }

    /// <summary>
    /// Replaces each requested Technology's yield modifier grants, scaling the whole numbers the request carries.
    /// </summary>
    /// <remarks>
    /// Keyed on (resource, biome), which is the unique index minus the Technology, so a re-priced grant is updated in place rather than deleted and reinserted.
    /// </remarks>
    private async Task SyncYieldModifierGrantsAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyYieldModifierGrant> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyYieldModifierGrants
                .Where(grant => touchedTechnologyIds.Contains(grant.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            Dictionary<(TileResource Resource, BiomeType? BiomeTypeId), (long FlatValue, long PercentValue)> desired = item.Dto.YieldModifierGrants
                .ToDictionary(
                    grant => (grant.Resource, grant.BiomeTypeId),
                    grant => (ScaledAmount.FromWhole(grant.FlatValue).RawValue, ScaledPercent.FromWholePercent(grant.PercentValue).RawValue));

            List<TechnologyYieldModifierGrant> current = [.. stored.Where(grant => grant.TechnologyId == technology.Id && technology.Id != 0)];

            context.TechnologyYieldModifierGrants.RemoveRange(current.Where(grant => !desired.ContainsKey((grant.Resource, grant.BiomeTypeId))));

            foreach (((TileResource resource, BiomeType? biomeTypeId), (long flatValue, long percentValue)) in desired)
            {
                TechnologyYieldModifierGrant? existing = current.FirstOrDefault(grant => grant.Resource == resource && grant.BiomeTypeId == biomeTypeId);

                if (existing is null)
                {
                    technology.YieldModifierGrants.Add(new TechnologyYieldModifierGrant
                    {
                        Resource = resource,
                        BiomeTypeId = biomeTypeId,
                        FlatValue = flatValue,
                        PercentValue = percentValue
                    });
                }
                else
                {
                    existing.FlatValue = flatValue;
                    existing.PercentValue = percentValue;
                }
            }
        }
    }

    /// <summary>
    /// Replaces each requested Technology's bonuses to a MapResourceType's harvest, scaling the whole points the request carries.
    /// </summary>
    /// <remarks>
    /// Keyed on the unique index minus the Technology, so a re-priced grant is updated in place rather than deleted and reinserted.
    /// </remarks>
    private async Task SyncMapResourceYieldGrantsAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        ReferenceLookups lookups,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyMapResourceYieldGrant> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyMapResourceYieldGrants
                .Where(grant => touchedTechnologyIds.Contains(grant.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            Dictionary<(int MapResourceTypeId, BiomeType? Biome, CampaignMapGeographyType? Geography), long> desired = item.Dto.MapResourceYieldGrants
                .ToDictionary(
                    grant => (lookups.YieldBonusTypes[grant.MapResourceTypeCode].Id, grant.BiomeTypeId, grant.CampaignMapGeographyTypeId),
                    grant => ScaledPercent.FromWholePercent(grant.MaximumBonusPercent).RawValue);

            List<TechnologyMapResourceYieldGrant> current = [.. stored.Where(grant => grant.TechnologyId == technology.Id && technology.Id != 0)];

            context.TechnologyMapResourceYieldGrants.RemoveRange(
                current.Where(grant => !desired.ContainsKey((grant.MapResourceTypeId, grant.BiomeTypeId, grant.CampaignMapGeographyTypeId))));

            foreach (((int mapResourceTypeId, BiomeType? biome, CampaignMapGeographyType? geography), long maximumBonus) in desired)
            {
                TechnologyMapResourceYieldGrant? existing = current.FirstOrDefault(grant => grant.MapResourceTypeId == mapResourceTypeId
                    && grant.BiomeTypeId == biome
                    && grant.CampaignMapGeographyTypeId == geography);

                if (existing is null)
                {
                    technology.MapResourceYieldGrants.Add(new TechnologyMapResourceYieldGrant
                    {
                        MapResourceTypeId = mapResourceTypeId,
                        BiomeTypeId = biome,
                        CampaignMapGeographyTypeId = geography,
                        MaximumBonus = maximumBonus
                    });
                }
                else
                {
                    existing.MaximumBonus = maximumBonus;
                }
            }
        }
    }

    /// <summary>
    /// Replaces each requested Technology's MapResource unlocks. The grant is all key, so there is nothing to update.
    /// </summary>
    private async Task SyncMapResourceUnlockGrantsAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        ReferenceLookups lookups,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyMapResourceUnlockGrant> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyMapResourceUnlockGrants
                .Where(grant => touchedTechnologyIds.Contains(grant.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            HashSet<(int MapResourceTypeId, int? LayerNumber)> desired =
                [.. item.Dto.MapResourceUnlockGrants.Select(grant => (lookups.DiscoveryTypes[grant.MapResourceTypeCode].Id, grant.LayerNumber))];

            List<TechnologyMapResourceUnlockGrant> current = [.. stored.Where(grant => grant.TechnologyId == technology.Id && technology.Id != 0)];

            context.TechnologyMapResourceUnlockGrants.RemoveRange(current.Where(grant => !desired.Contains((grant.MapResourceTypeId, grant.LayerNumber))));

            foreach ((int mapResourceTypeId, int? layerNumber) in desired.Where(key => !current.Any(grant => (grant.MapResourceTypeId, grant.LayerNumber) == key)))
            {
                technology.MapResourceUnlockGrants.Add(new TechnologyMapResourceUnlockGrant { MapResourceTypeId = mapResourceTypeId, LayerNumber = layerNumber });
            }
        }
    }

    /// <summary>
    /// Replaces each requested Technology's changes to Discovery Likelihood, scaling the whole numbers the request carries.
    /// </summary>
    /// <remarks>
    /// Keyed on the unique index minus the Technology, so a retuned grant is updated in place rather than deleted and reinserted.
    /// </remarks>
    private async Task SyncMapResourceDiscoveryGrantsAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        ReferenceLookups lookups,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyMapResourceDiscoveryGrant> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyMapResourceDiscoveryGrants
                .Where(grant => touchedTechnologyIds.Contains(grant.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            Dictionary<(int? TypeId, int? CategoryId), UpsertTechnologyMapResourceDiscoveryGrantDto> desired = item.Dto.MapResourceDiscoveryGrants
                .ToDictionary(grant => (
                    grant.MapResourceTypeCode is null ? (int?)null : lookups.DiscoveryTypes[grant.MapResourceTypeCode].Id,
                    grant.MapResourceCategoryCode is null ? (int?)null : lookups.MapResourceCategories[grant.MapResourceCategoryCode]));

            List<TechnologyMapResourceDiscoveryGrant> current = [.. stored.Where(grant => grant.TechnologyId == technology.Id && technology.Id != 0)];

            context.TechnologyMapResourceDiscoveryGrants.RemoveRange(current.Where(grant => !desired.ContainsKey((grant.MapResourceTypeId, grant.MapResourceCategoryId))));

            foreach (((int? typeId, int? categoryId), UpsertTechnologyMapResourceDiscoveryGrantDto dto) in desired)
            {
                TechnologyMapResourceDiscoveryGrant? grant = current.FirstOrDefault(existing => existing.MapResourceTypeId == typeId && existing.MapResourceCategoryId == categoryId);

                if (grant is null)
                {
                    grant = new TechnologyMapResourceDiscoveryGrant { MapResourceTypeId = typeId, MapResourceCategoryId = categoryId };
                    technology.MapResourceDiscoveryGrants.Add(grant);
                }

                grant.FlatValue = ScaledPercent.FromWholePercent(dto.FlatValue).RawValue;
                grant.PercentValue = ScaledPercent.FromWholePercent(dto.PercentValue).RawValue;
            }
        }
    }

    /// <summary>
    /// Replaces each requested Technology's requirements.
    /// </summary>
    /// <remarks>
    /// Keyed on the unique index minus the Technology, so a changed count is updated in place rather than deleted and reinserted.
    /// </remarks>
    private async Task SyncRequirementsAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyRequirement> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyRequirements
                .Where(requirement => touchedTechnologyIds.Contains(requirement.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            Dictionary<(TechnologyRequirementKind Kind, BiomeType? Biome, CampaignMapGeographyType? Geography), int> desired = item.Dto.Requirements
                .ToDictionary(
                    requirement => (requirement.Kind, requirement.BiomeTypeId, requirement.CampaignMapGeographyTypeId),
                    requirement => requirement.RequiredCount);

            Dictionary<(TechnologyRequirementKind Kind, BiomeType? Biome, CampaignMapGeographyType? Geography), TechnologyRequirement> current = stored
                .Where(requirement => requirement.TechnologyId == technology.Id && technology.Id != 0)
                .ToDictionary(requirement => (requirement.Kind, requirement.BiomeTypeId, requirement.CampaignMapGeographyTypeId));

            context.TechnologyRequirements.RemoveRange(current.Where(entry => !desired.ContainsKey(entry.Key)).Select(entry => entry.Value));

            foreach (((TechnologyRequirementKind Kind, BiomeType? Biome, CampaignMapGeographyType? Geography) key, int requiredCount) in desired)
            {
                if (current.TryGetValue(key, out TechnologyRequirement? existing))
                {
                    existing.RequiredCount = requiredCount;
                }
                else
                {
                    technology.Requirements.Add(new TechnologyRequirement
                    {
                        Kind = key.Kind,
                        RequiredCount = requiredCount,
                        BiomeTypeId = key.Biome,
                        CampaignMapGeographyTypeId = key.Geography
                    });
                }
            }
        }
    }

    /// <summary>
    /// Replaces each requested Technology's officer rank grants.
    /// </summary>
    /// <remarks>
    /// Keyed on (domain, level), which is the primary key minus the Technology. The grant carries no payload beyond its key, so there is nothing to update - only
    /// to add or remove.
    /// </remarks>
    private async Task SyncOfficerRankGrantsAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyOfficerRankGrant> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyOfficerRankGrants
                .Where(grant => touchedTechnologyIds.Contains(grant.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            HashSet<(DomainType MovementDomain, int Level)> desired = [.. item.Dto.OfficerRankGrants.Select(grant => (grant.MovementDomain, grant.Level))];

            List<TechnologyOfficerRankGrant> current = [.. stored.Where(grant => grant.TechnologyId == technology.Id && technology.Id != 0)];

            context.TechnologyOfficerRankGrants.RemoveRange(current.Where(grant => !desired.Contains((grant.MovementDomain, grant.Level))));

            foreach ((DomainType movementDomain, int level) in desired.Where(key => !current.Any(grant => (grant.MovementDomain, grant.Level) == key)))
            {
                technology.OfficerRankGrants.Add(new TechnologyOfficerRankGrant
                {
                    MovementDomain = movementDomain,
                    Level = level
                });
            }
        }
    }

    private async Task SyncExperienceTypesAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        ReferenceLookups lookups,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyExperienceType> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyExperienceTypes
                .Where(mapping => touchedTechnologyIds.Contains(mapping.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            HashSet<int> desired = [.. item.Dto.ExperienceTypeCodes.Select(code => lookups.ExperienceTypes[code])];

            List<TechnologyExperienceType> current = [.. stored.Where(mapping => mapping.TechnologyId == technology.Id && technology.Id != 0)];

            context.TechnologyExperienceTypes.RemoveRange(current.Where(mapping => !desired.Contains(mapping.ExperienceTypeId)));

            // The mapping carries no payload beyond its own key, so there is nothing to update - only to add or remove.
            foreach (int experienceTypeId in desired.Where(id => !current.Any(mapping => mapping.ExperienceTypeId == id)))
            {
                technology.ExperienceTypes.Add(new TechnologyExperienceType
                {
                    ExperienceTypeId = experienceTypeId
                });
            }
        }
    }

    /// <summary>
    /// Replaces each technology's prerequisite edges, comparing in code-space.
    /// </summary>
    /// <remarks>
    /// Code-space rather than id-space because a prerequisite may point at a Technology this same request is creating, which has no id until the save.
    /// </remarks>
    private async Task SyncPrerequisitesAsync(
        TechnologyPlan[] plan,
        Dictionary<string, Technology> technologiesByCode,
        Dictionary<string, Technology> referencedTechnologies,
        int[] touchedTechnologyIds,
        CancellationToken cancellationToken)
    {
        List<TechnologyPrerequisite> stored = touchedTechnologyIds.Length == 0
            ? []
            : await context.TechnologyPrerequisites
                .Include(prerequisite => prerequisite.PrerequisiteTechnology)
                .Where(prerequisite => touchedTechnologyIds.Contains(prerequisite.TechnologyId))
                .ToListAsync(cancellationToken);

        foreach (TechnologyPlan item in plan)
        {
            Technology technology = technologiesByCode[item.Dto.Code];

            Dictionary<string, TechnologyPrerequisiteKind> desired = item.Dto.Prerequisites
                .ToDictionary(prerequisite => prerequisite.PrerequisiteTechnologyCode, prerequisite => prerequisite.PrerequisiteKind, _CODE_COMPARER);

            List<TechnologyPrerequisite> current =
                [.. stored.Where(prerequisite => prerequisite.TechnologyId == technology.Id && technology.Id != 0)];

            context.TechnologyPrerequisites.RemoveRange(
                current.Where(prerequisite => !desired.ContainsKey(prerequisite.PrerequisiteTechnology.Code)));

            foreach ((string prerequisiteCode, TechnologyPrerequisiteKind kind) in desired)
            {
                TechnologyPrerequisite? existing =
                    current.FirstOrDefault(prerequisite => _CODE_COMPARER.Equals(prerequisite.PrerequisiteTechnology.Code, prerequisiteCode));

                if (existing is null)
                {
                    // The target may be in this request or already in the database; either way it is linked by navigation so EF resolves both keys.
                    Technology target = technologiesByCode.TryGetValue(prerequisiteCode, out Technology? fromRequest)
                        ? fromRequest
                        : referencedTechnologies[prerequisiteCode];

                    technology.Prerequisites.Add(new TechnologyPrerequisite
                    {
                        PrerequisiteTechnology = target,
                        PrerequisiteKind = kind
                    });
                }
                else
                {
                    existing.PrerequisiteKind = kind;
                }
            }
        }
    }

    /// <summary>
    /// One requested technology with its sort order resolved.
    /// </summary>
    private sealed record TechnologyPlan(UpsertTechnologyDto Dto, int SortOrder);

    /// <summary>
    /// A MapResourceType a yield bonus names, with what decides whether the bonus could ever do anything.
    /// </summary>
    private sealed record YieldBonusType(int Id, bool CanHaveBonus, IReadOnlyCollection<HabitatScope> Habitats)
    {
        public bool HasHabitat(BiomeType? biome, CampaignMapGeographyType? geography)
        {
            return Habitats.Any(habitat => (biome is null || habitat.BiomeTypeId == biome)
                && (geography is null || habitat.CampaignMapGeographyTypeId is null || habitat.CampaignMapGeographyTypeId == geography));
        }
    }

    /// <summary>
    /// A MapResourceType an unlock or likelihood grant names, with what decides whether the grant could do anything.
    /// </summary>
    private sealed record DiscoveryType(int Id, bool IsLocked, bool IsFoundOnSight, IReadOnlyDictionary<int, bool> LayerLocks)
    {
        /// <summary>
        /// Found on sight covers only the surface, so a deeper layer is still rolled for.
        /// </summary>
        public bool IsEverRolledFor => !IsFoundOnSight || LayerLocks.Keys.Any(layerNumber => layerNumber > 1);

        public bool HasLock(int? layerNumber)
        {
            return layerNumber is null ? IsLocked : LayerLocks.GetValueOrDefault(layerNumber.Value);
        }
    }

    /// <summary>
    /// Code-to-id maps for everything a cost, grant or experience mapping can point at.
    /// </summary>
    private sealed record ReferenceLookups(
        Dictionary<string, int> Assets,
        Dictionary<string, int> AssetMetaCategories,
        Dictionary<string, int> UnitComponents,
        Dictionary<string, int> UnitTemplates,
        Dictionary<string, int> MapResourceTypes,
        Dictionary<string, YieldBonusType> YieldBonusTypes,
        Dictionary<string, DiscoveryType> DiscoveryTypes,
        Dictionary<string, int> MapResourceCategories,
        Dictionary<string, int> ExperienceTypes,
        HashSet<(BiomeType Biome, TileResource Resource)> YieldBases,
        HashSet<BiomeType> RequirementBiomes,
        HashSet<CampaignMapGeographyType> RequirementGeographies)
    {
        /// <summary>
        /// Whether a biome has a base value for a resource, which is the only thing that makes a modifier grant against it capable of doing anything.
        /// </summary>
        public bool HasYieldBase(BiomeType biome, TileResource resource)
        {
            return YieldBases.Contains((biome, resource));
        }

        /// <summary>
        /// Resolves a grant target's code against the catalogue its type names, or null when it does not resolve.
        /// </summary>
        public int? ResolveGrantTarget(TechnologyGrantTargetType targetType, string targetCode)
        {
            Dictionary<string, int> lookup = targetType switch
            {
                TechnologyGrantTargetType.Asset => Assets,
                TechnologyGrantTargetType.AssetMetaCategory => AssetMetaCategories,
                TechnologyGrantTargetType.UnitComponent => UnitComponents,
                TechnologyGrantTargetType.UnitTemplate => UnitTemplates,
                TechnologyGrantTargetType.MapResourceType => MapResourceTypes,
                _ => []
            };

            return lookup.TryGetValue(targetCode, out int id) ? id : null;
        }
    }
}
