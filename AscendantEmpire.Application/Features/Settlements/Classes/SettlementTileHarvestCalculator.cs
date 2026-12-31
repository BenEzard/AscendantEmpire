using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// What a Settlement's owner gets from its territory: their yields, the workers each biome takes, their strip rates, and how each Asset is priced.
/// </summary>
/// <param name="RationCostByAssetId">What one ration of the people's Food set costs in each of its Assets, which ranks tiles by food.</param>
/// <param name="RiverBonus">What each river edge is worth, or <see langword="null"/> for the game's own figures.</param>
internal sealed record SettlementHarvestValues(
    PlayerYieldValues Yields,
    PlayerLabourRequirements Labour,
    PlayerExtractionRates Rates,
    IReadOnlyDictionary<SustenanceResource, int> SustenanceAssetIds,
    IReadOnlyDictionary<MaterialResource, int> MaterialAssetIds,
    IReadOnlyDictionary<int, long> RationCostByAssetId,
    RiverBonusValues? RiverBonus = null);

/// <summary>
/// One workable tile fully worked: the workers it takes, its owner's full yield of each Asset, the scores auto-selection ranks it by, and the patches on it.
/// </summary>
internal sealed record SettlementTileHarvest(
    int Requirement,
    IReadOnlyDictionary<int, ScaledAmount> FullYieldByAssetId,
    ScaledAmount FoodRations,
    ScaledAmount Materials,
    IReadOnlyList<SettlementPatch> Patches);

/// <summary>
/// What one patch gave a Settlement this Round, raw by Asset, and what it costs the patch: units of it, or for a Distribution the sum of its Assets taken.
/// </summary>
internal sealed record SettlementPatchTake(SettlementPatch Patch, IReadOnlyDictionary<int, long> AssetsRawByAssetId, long ChargeRaw);

/// <summary>
/// Everything a Settlement took off its tiles this Round, by Asset, and what each patch gave towards it.
/// </summary>
internal sealed record SettlementHarvestTake(IReadOnlyDictionary<int, ScaledAmount> TakenByAssetId, IReadOnlyList<SettlementPatchTake> PatchTakes);

/// <summary>
/// What a Settlement's tiles give when worked, where its workers go, and what they bring in.
/// </summary>
/// <remarks>
/// Pure, so the harvest at the start of a Round and the food simulator share it.
/// </remarks>
internal static class SettlementTileHarvestCalculator
{
    private static readonly SustenanceResource[] _SUSTENANCE_RESOURCES = Enum.GetValues<SustenanceResource>();

    private static readonly MaterialResource[] _MATERIAL_RESOURCES = Enum.GetValues<MaterialResource>();

    /// <summary>
    /// What one workable tile gives its owner when fully worked, its patches included, and the workers that takes.
    /// </summary>
    /// <remarks>
    /// A patch's take joins the scores auto-selection ranks by, but not <see cref="SettlementTileHarvest.FullYieldByAssetId"/>: a patch is a stock rather than a
    /// rate, so its take is measured again against the tile's actual staffing (<see cref="MeasurePatchTake"/>). Patch food the people do not eat counts as materials.
    /// A patch's yield bonus counts at its average, so a lucky roll does not move the workers.
    /// </remarks>
    public static SettlementTileHarvest MeasureFullYield(BiomeType biome, bool isWater, TileRivers? rivers, IReadOnlyList<SettlementPatch> patches, SettlementHarvestValues values)
    {
        ArgumentNullException.ThrowIfNull(patches);
        ArgumentNullException.ThrowIfNull(values);

        var fullYieldByAssetId = new Dictionary<int, ScaledAmount>();
        ScaledAmount foodRations = ScaledAmount.Zero;
        ScaledAmount materials = ScaledAmount.Zero;

        foreach (SustenanceResource resource in _SUSTENANCE_RESOURCES)
        {
            // A missing Asset is a seeding fault, which SustenanceAssetReader documents.
            if (values.SustenanceAssetIds.TryGetValue(resource, out int assetId) == false)
            {
                continue;
            }

            ScaledAmount? riverFish = values.Yields.GetValue(biome, TileResource.RiverFish);
            ScaledAmount? yieldValue = RiverSustenanceBonus.Apply(values.Yields.GetValue(biome, resource), riverFish, resource, rivers, isWater, values.RiverBonus);

            if (yieldValue is null || yieldValue.Value <= ScaledAmount.Zero)
            {
                continue;
            }

            fullYieldByAssetId[assetId] = yieldValue.Value;

            // Food the people do not eat, such as fodder, is banked but does not make a tile worth picking for food.
            if (values.RationCostByAssetId.TryGetValue(assetId, out long amountPerUnit))
            {
                foodRations += new CarriedRation(assetId, yieldValue.Value.RawValue, amountPerUnit).InRations;
            }
        }

        // There is no river bonus, since a river adds only food.
        foreach (MaterialResource resource in _MATERIAL_RESOURCES)
        {
            // A missing Asset is a seeding fault, which IMaterialAssetReader documents.
            if (values.MaterialAssetIds.TryGetValue(resource, out int assetId) == false)
            {
                continue;
            }

            ScaledAmount? yieldValue = values.Yields.GetValue(biome, resource);

            if (yieldValue is null || yieldValue.Value <= ScaledAmount.Zero)
            {
                continue;
            }

            fullYieldByAssetId[assetId] = yieldValue.Value;
            materials += yieldValue.Value;
        }

        int requirement = values.Labour.GetRequirement(biome);

        foreach (SettlementPatch patch in patches)
        {
            SettlementPatchTake? fullyStaffed = MeasurePatchTake(patch, values.Rates, requirement, requirement, PatchYieldBonusRules.AVERAGE_SHARE);

            foreach ((int assetId, long amountRaw) in fullyStaffed?.AssetsRawByAssetId ?? new Dictionary<int, long>())
            {
                if (values.RationCostByAssetId.TryGetValue(assetId, out long amountPerUnit))
                {
                    foodRations += new CarriedRation(assetId, amountRaw, amountPerUnit).InRations;
                }
                else
                {
                    materials += ScaledAmount.FromRaw(amountRaw);
                }
            }
        }

        return new SettlementTileHarvest(requirement, fullYieldByAssetId, foodRations, materials, patches);
    }

    /// <summary>
    /// What one patch gives at the tile's staffing in strip mode, and what that costs it, or <see langword="null"/> when it gives nothing.
    /// </summary>
    /// <remarks>
    /// A single-quantity patch is charged the whole take whatever its switches leave on, since the yields switched off are extracted and lost. A Distribution is
    /// charged only the whole units its split gives, so what the floors drop stays on the tile. The yield bonus is never charged, and a Distribution gets none.
    /// </remarks>
    /// <param name="bonusShare">How much of the patch's maximum yield bonus it gives, from 0 to 1.</param>
    public static SettlementPatchTake? MeasurePatchTake(SettlementPatch patch, PlayerExtractionRates rates, long workers, int requirement, decimal bonusShare)
    {
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(rates);

        // TODO: The take mode is a Settlement setting, with a Player-wide default, that a later ticket adds. Every Settlement strips until then.
        ScaledPercent? stripRate = rates.GetStripRate(patch.ExtractionMethod);

        if (stripRate is null)
        {
            return null;
        }

        long takeRaw = SettlementPatchHarvestCalculator.CalculateTakeRaw(
            patch.QuantityRaw,
            patch.FirstWorkedQuantityRaw,
            patch.GrowthPercentage,
            stripRate.Value,
            workers,
            requirement,
            PatchTakeMode.Strip);

        if (takeRaw <= 0)
        {
            return null;
        }

        if (patch.IsDistribution)
        {
            IReadOnlyDictionary<int, long> split = SettlementPatchHarvestCalculator.SplitDistributionTake(patch.Amounts, takeRaw);

            return split.Count == 0 ? null : new SettlementPatchTake(patch, split, split.Values.Sum());
        }

        Dictionary<int, long> assetsRaw = patch.Yields
            .Select(yield => (yield.AssetId, AmountRaw: TakeResourcesRules.CalculateAssetAmountRaw(takeRaw, yield.AmountPerUnit)))
            .Where(entry => entry.AmountRaw > 0)
            .ToDictionary(entry => entry.AssetId, entry => PatchYieldBonusRules.Apply(entry.AmountRaw, patch.MaximumYieldBonus, bonusShare));

        return new SettlementPatchTake(patch, assetsRaw, takeRaw);
    }

    /// <summary>
    /// Places one Settlement's workers: on its own tile, then the player's tiles still in the territory in order, then the best of the rest, never on an Excluded one.
    /// </summary>
    /// <remarks>
    /// Stored Auto tiles count for nothing: they compete again with every other tile, so the picks follow what the land gives this Round.
    /// </remarks>
    /// <param name="stored">The expansion order as stored.</param>
    /// <param name="harvestByTileId">Every tile that can be worked this Round, fully worked.</param>
    public static WorkAllocation AllocateWorkers(
        int workforce,
        int ownTileId,
        IReadOnlySet<int> territoryIds,
        IReadOnlyCollection<ExpansionTileRow> stored,
        IReadOnlyDictionary<int, SettlementTileHarvest> harvestByTileId)
    {
        ArgumentNullException.ThrowIfNull(harvestByTileId);

        ExpansionTileRow[] playerSettled = [.. ExpansionOrderRules.Read(ownTileId, stored, territoryIds).Where(row => row.Selection != SettlementTileSelection.Auto)];
        IEnumerable<ExpansionTileRow> order = playerSettled.Where(row => row.Selection == SettlementTileSelection.Player);

        // A tile that cannot be worked keeps its place but needs nobody, so its requirement is never read.
        LabourTile[] labourTiles =
        [
            .. order.Select(row => harvestByTileId.TryGetValue(row.CampaignMapId, out SettlementTileHarvest? tile)
                ? new LabourTile(row.CampaignMapId, tile.Requirement, IsWorkable: true)
                : new LabourTile(row.CampaignMapId, LabourRequirementCalculator.MINIMUM_REQUIREMENT, IsWorkable: false))
        ];

        // Excluded tiles too, so they are never candidates.
        HashSet<int> playerSettledIds = [.. playerSettled.Select(row => row.CampaignMapId)];

        IReadOnlyList<CandidateTile> candidates = SettlementWorkAllocation.RankCandidates(harvestByTileId
            .Where(entry => playerSettledIds.Contains(entry.Key) == false)
            .Select(entry => new CandidateTile(entry.Key, entry.Value.Requirement, entry.Value.FoodRations, entry.Value.Materials)));

        return SettlementWorkAllocation.Allocate(workforce, labourTiles, candidates);
    }

    /// <summary>
    /// What the workers bring in from the tiles they were placed on, and what each patch gives towards it.
    /// </summary>
    /// <param name="getBonusShare">The share of the maximum yield bonus this Round's harvest of a MapResourceType gives, by the type's id. Asked only for a patch that has a bonus.</param>
    public static SettlementHarvestTake MeasureTake(
        WorkAllocation allocation,
        IReadOnlyDictionary<int, SettlementTileHarvest> harvestByTileId,
        PlayerExtractionRates rates,
        Func<int, decimal> getBonusShare)
    {
        ArgumentNullException.ThrowIfNull(allocation);
        ArgumentNullException.ThrowIfNull(harvestByTileId);
        ArgumentNullException.ThrowIfNull(getBonusShare);

        var takenByAssetId = new Dictionary<int, ScaledAmount>();
        List<SettlementPatchTake> patchTakes = [];

        foreach (StaffedTile staffed in allocation.Tiles)
        {
            if (harvestByTileId.TryGetValue(staffed.CampaignMapId, out SettlementTileHarvest? tileHarvest) == false)
            {
                continue;
            }

            foreach ((int assetId, ScaledAmount fullYield) in tileHarvest.FullYieldByAssetId)
            {
                ScaledAmount take = SettlementHarvestCalculator.CalculateTake(fullYield, staffed.Workers, staffed.Requirement);

                if (take > ScaledAmount.Zero)
                {
                    takenByAssetId[assetId] = takenByAssetId.GetValueOrDefault(assetId) + take;
                }
            }

            foreach (SettlementPatch patch in tileHarvest.Patches)
            {
                decimal bonusShare = patch.MaximumYieldBonus.RawValue > 0 ? getBonusShare(patch.MapResourceTypeId) : 0;
                SettlementPatchTake? patchTake = MeasurePatchTake(patch, rates, staffed.Workers, staffed.Requirement, bonusShare);

                if (patchTake is null)
                {
                    continue;
                }

                patchTakes.Add(patchTake);

                foreach ((int assetId, long amountRaw) in patchTake.AssetsRawByAssetId)
                {
                    takenByAssetId[assetId] = takenByAssetId.GetValueOrDefault(assetId) + ScaledAmount.FromRaw(amountRaw);
                }
            }
        }

        return new SettlementHarvestTake(takenByAssetId, patchTakes);
    }
}
