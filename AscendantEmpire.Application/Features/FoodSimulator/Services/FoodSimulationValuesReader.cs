using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.FoodSimulator.Services;

/// <inheritdoc cref="IFoodSimulationValuesReader" />
internal sealed class FoodSimulationValuesReader(
    ISustenanceAssetReader sustenanceAssetReader,
    IMaterialAssetReader materialAssetReader,
    ISupplySetMembershipReader supplySetMembershipReader,
    IMapResourceRegenerationReader mapResourceReader) : IFoodSimulationValuesReader
{
    public async Task<ServiceResult<FoodSimulationValues>> GetValuesAsync(AscendantEmpireContext context, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        List<string> errors = [];

        // Scalars only off the compiled template, which keeps this read off the EF complex types it owns - see docs/testing.md.
        var settler = await context.UnitTemplates
            .Where(template => template.Code == GameSetupService.SETTLER_TEMPLATE_CODE && template.GameId == null && template.Compiled != null)
            .Select(template => new
            {
                template.Compiled!.Power,
                template.Compiled.CampaignMovementPoints,
                template.Compiled.FoodSupplySetId,
                template.Compiled.FoodQuantity,
                SpawnSize = template.Compiled.OrganisationTag != null ? template.Compiled.OrganisationTag.UnledDefaultSize : null
            })
            .FirstOrDefaultAsync(cancelToken);

        if (settler is null)
        {
            errors.Add($"The '{GameSetupService.SETTLER_TEMPLATE_CODE}' template was not found, or has not been compiled.");
        }

        SettlementDiet? diet = await SettlementDiet.ReadAsync(context, cancelToken);

        if (diet is null)
        {
            errors.Add("The human body has no Food requirement, so what a Settlement's people eat is unknown.");
        }

        string villageCode = SettlementTierRules.For(SettlementTier.Village)!.StructureCode;

        long? villageBuildPoints = await context.Structures
            .Where(structure => structure.Code == villageCode)
            .Select(structure => (long?)structure.BuildPointsRequired)
            .SingleOrDefaultAsync(cancelToken);

        if (villageBuildPoints is null)
        {
            errors.Add($"The '{villageCode}' structure was not found.");
        }

        List<CampaignBiome> biomes = await context.CampaignBiomes.AsNoTracking().ToListAsync(cancelToken);

        if (biomes.Count == 0)
        {
            errors.Add("No Biomes were found.");
        }

        IReadOnlyDictionary<SustenanceResource, int> sustenanceAssetIds = await sustenanceAssetReader.GetAssetIdsAsync(context, cancelToken);

        if (sustenanceAssetIds.ContainsKey(SustenanceResource.Forage) == false)
        {
            errors.Add("The Forage asset was not found.");
        }

        if (errors.Count > 0)
        {
            return ServiceResult<FoodSimulationValues>.Fail(errors);
        }

        int[] foodSetIds = [diet!.SupplySetId, .. settler!.FoodSupplySetId is int settlerSetId ? new[] { settlerSetId } : []];

        IReadOnlyDictionary<int, IReadOnlyDictionary<int, long>> rationCostsBySetId = await supplySetMembershipReader.GetAmountsPerUnitAsync(context, [.. foodSetIds.Distinct()], cancelToken);

        return ServiceResult<FoodSimulationValues>.Succeed(new FoodSimulationValues
        {
            Biomes = biomes.ToDictionary(biome => biome.BiomeTypeId, ToSimulationBiome),
            WaterGeographies = (await context.CampaignGeographies
                .Where(geography => geography.IsWater)
                .Select(geography => geography.CampaignMapGeographyTypeId)
                .ToListAsync(cancelToken)).ToHashSet(),
            SustenanceAssetIds = sustenanceAssetIds,
            MaterialAssetIds = await materialAssetReader.GetAssetIdsAsync(context, cancelToken),
            StorageClassIdByBankableAssetId = await context.Assets
                .Where(asset => asset.StorageScope == AssetStorageScope.SettlementBank)
                .ToDictionaryAsync(asset => asset.Id, asset => asset.StorageClassId, cancelToken),
            MapResourceTypes = await ReadMapResourceTypesAsync(context, cancelToken),
            CivilianDiet = BuildDiet(diet.SupplySetId, diet.QuantityPerPerson, rationCostsBySetId),
            Settler = new FoodSimulationSettler(
                ScaledAmount.FromRaw(settler.Power),
                ScaledAmount.FromRaw(settler.CampaignMovementPoints),
                BuildDiet(settler.FoodSupplySetId, settler.FoodQuantity, rationCostsBySetId)) { SpawnSize = settler.SpawnSize },
            VillageBuildPoints = ScaledAmount.FromRaw(villageBuildPoints!.Value),
            YieldModifiersByTechnologyId = await ReadTechnologyYieldModifiersAsync(context, cancelToken),
            PatchYieldBonusesByTechnologyId = await ReadTechnologyPatchYieldBonusesAsync(context, cancelToken),
            ExtractableTypeIdsByTechnologyId = await ReadTechnologyExtractableTypeIdsAsync(context, cancelToken)
        });
    }

    /// <summary>
    /// Only the renewable types that require research, since opening any other would change nothing in a simulation.
    /// </summary>
    private static async Task<IReadOnlyDictionary<int, IReadOnlyList<int>>> ReadTechnologyExtractableTypeIdsAsync(AscendantEmpireContext context, CancellationToken cancelToken)
    {
        var grants = await context.TechnologyGrants
            .Where(grant => grant.TargetType == TechnologyGrantTargetType.MapResourceType && grant.GrantEffect == TechnologyGrantEffect.Unlock)
            .Where(grant => context.MapResourceTypes.Any(type => type.Id == grant.TargetId && type.IsRenewable && type.RequiresResearchToExtract))
            .Select(grant => new { grant.TechnologyId, grant.TargetId })
            .ToListAsync(cancelToken);

        return grants
            .GroupBy(grant => grant.TechnologyId)
            .ToDictionary(group => group.Key, IReadOnlyList<int> (group) => [.. group.Select(grant => grant.TargetId)]);
    }

    private static async Task<IReadOnlyDictionary<int, IReadOnlyList<PatchYieldBonus>>> ReadTechnologyPatchYieldBonusesAsync(AscendantEmpireContext context, CancellationToken cancelToken)
    {
        var grants = await context.TechnologyMapResourceYieldGrants
            .Select(grant => new { grant.TechnologyId, Bonus = new PatchYieldBonus(grant.MapResourceTypeId, grant.BiomeTypeId, grant.CampaignMapGeographyTypeId, grant.MaximumBonus) })
            .ToListAsync(cancelToken);

        return grants
            .GroupBy(grant => grant.TechnologyId)
            .ToDictionary(group => group.Key, IReadOnlyList<PatchYieldBonus> (group) => [.. group.Select(grant => grant.Bonus)]);
    }

    private static async Task<IReadOnlyDictionary<int, IReadOnlyList<YieldModifier>>> ReadTechnologyYieldModifiersAsync(AscendantEmpireContext context, CancellationToken cancelToken)
    {
        var grants = await context.TechnologyYieldModifierGrants
            .Select(grant => new { grant.TechnologyId, Modifier = new YieldModifier(grant.Resource, grant.BiomeTypeId, grant.FlatValue, grant.PercentValue) })
            .ToListAsync(cancelToken);

        return grants
            .GroupBy(grant => grant.TechnologyId)
            .ToDictionary(group => group.Key, IReadOnlyList<YieldModifier> (group) => [.. group.Select(grant => grant.Modifier)]);
    }

    /// <summary>
    /// A diet with no Food set eats nothing, as the game reads it.
    /// </summary>
    private static FoodSimulationDiet BuildDiet(int? supplySetId, long? quantityRaw, IReadOnlyDictionary<int, IReadOnlyDictionary<int, long>> rationCostsBySetId)
    {
        return supplySetId is int setId
            ? new FoodSimulationDiet(ScaledAmount.FromRaw(quantityRaw ?? 0), rationCostsBySetId.GetValueOrDefault(setId) ?? new Dictionary<int, long>())
            : new FoodSimulationDiet(ScaledAmount.Zero, new Dictionary<int, long>());
    }

    private static FoodSimulationBiome ToSimulationBiome(CampaignBiome biome)
    {
        (TileResource Resource, long? BaseValueRaw)[] baseValues =
        [
            (TileResource.Forage, biome.BaseForageValue),
            (TileResource.Hunt, biome.BaseHuntValue),
            (TileResource.Fish, biome.BaseFishValue),
            (TileResource.RiverFish, biome.BaseRiverFishValue),
            (TileResource.Fodder, biome.BaseFodderValue),
            (TileResource.Wood, biome.BaseWoodValue),
            (TileResource.Stone, biome.BaseStoneValue),
            (TileResource.Bone, biome.BaseBoneValue)
        ];

        return new FoodSimulationBiome(
            biome.IsWater,
            biome.RegenerationPercent,
            biome.LabourRequirement,
            baseValues.Where(entry => entry.BaseValueRaw is not null).ToDictionary(entry => entry.Resource, entry => ScaledAmount.FromRaw(entry.BaseValueRaw!.Value)));
    }

    private async Task<IReadOnlyDictionary<int, FoodSimulationMapResourceType>> ReadMapResourceTypesAsync(AscendantEmpireContext context, CancellationToken cancelToken)
    {
        ILookup<int, RenewableHabitat> habitatsByTypeId = (await mapResourceReader.GetRenewableHabitatConfigAsync(context, cancelToken)).ToLookup(habitat => habitat.MapResourceTypeId);

        var types = await context.MapResourceTypes
            .Where(type => type.IsRenewable)
            .Select(type => new
            {
                type.Id,
                type.Code,
                type.ExtractionMethod,
                type.IsDistribution,
                type.RequiresResearchToExtract,
                Yields = type.Yields
                    .OrderBy(yield => yield.AssetId)
                    .Select(yield => new FoodSimulationYield(yield.AssetId, yield.AmountPerUnit, yield.IsEnabledByDefault))
                    .ToList()
            })
            .ToListAsync(cancelToken);

        return types.ToDictionary(
            type => type.Id,
            type => new FoodSimulationMapResourceType(type.Id, type.Code, type.ExtractionMethod, type.IsDistribution, type.Yields, [.. habitatsByTypeId[type.Id]])
            {
                RequiresResearchToExtract = type.RequiresResearchToExtract
            });
    }
}
