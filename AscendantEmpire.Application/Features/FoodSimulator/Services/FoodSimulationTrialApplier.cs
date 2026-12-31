using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.FoodSimulator.Services;

/// <summary>
/// Makes the altered copy of the game's figures that a trial run plays with.
/// </summary>
internal static class FoodSimulationTrialApplier
{
    /// <summary>
    /// The values with a trial's changes made to them. The values given are left as they are.
    /// </summary>
    /// <exception cref="ArgumentException">A change is out of range, or names something the values do not hold.</exception>
    public static FoodSimulationValues Apply(FoodSimulationValues values, FoodSimulationTrial trial)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(trial);

        Require(trial.VillageBuildPoints is null || trial.VillageBuildPoints > ScaledAmount.Zero, "The village's build points must be above 0.");

        FoodSimulationValues altered = values with
        {
            Biomes = Override(values.Biomes, trial.Biomes, "Biome", ApplyBiome),
            MapResourceTypes = Override(values.MapResourceTypes, trial.MapResourceTypes, "renewable MapResource type Id", ApplyMapResource),
            VillageBuildPoints = trial.VillageBuildPoints ?? values.VillageBuildPoints,
            Rules = ApplyRules(values.Rules, trial),
            Modifiers = trial.Modifiers
        };

        ValidateModifiers(altered);

        return altered;
    }

    private static FoodSimulationBiome ApplyBiome(BiomeType biomeType, FoodSimulationBiome biome, FoodSimulationBiomeTrial trial)
    {
        FoodSimulationBiome altered = biome with
        {
            BaseValues = Override(biome.BaseValues, trial.BaseValues),
            RegenerationPercent = trial.RegenerationPercent ?? biome.RegenerationPercent,
            LabourRequirement = trial.LabourRequirement ?? biome.LabourRequirement
        };

        bool hasSustenance = altered.BaseValues.ContainsKey(TileResource.RiverFish)
            || Enum.GetValues<SustenanceResource>().Any(resource => altered.BaseValues.ContainsKey((TileResource)resource));

        Require(trial.BaseValues.All(entry => Enum.IsDefined(entry.Key) && entry.Value >= ScaledAmount.Zero), $"{biomeType}: a yield cannot be negative.");
        Require(trial.RegenerationPercent is null or (> 0 and <= 1), $"{biomeType}: the Regeneration Percent must be above 0 and at most 1.");
        Require(hasSustenance == false || altered.RegenerationPercent is not null, $"{biomeType}: a Biome with food needs a Regeneration Percent.");
        Require(altered.LabourRequirement >= LabourRequirementCalculator.MINIMUM_REQUIREMENT, $"{biomeType}: the labour requirement must be at least {LabourRequirementCalculator.MINIMUM_REQUIREMENT}.");

        return altered;
    }

    private static FoodSimulationMapResourceType ApplyMapResource(int typeId, FoodSimulationMapResourceType type, FoodSimulationMapResourceTrial trial)
    {
        foreach ((int assetId, ScaledAmount amount) in trial.AmountPerUnitByAssetId)
        {
            Require(type.Yields.Any(yield => yield.AssetId == assetId), $"{type.Code} does not yield Asset Id {assetId}.");
            Require(amount > ScaledAmount.Zero, $"{type.Code}: a yield must be above 0.");
        }

        foreach (FoodSimulationHabitatTrial habitat in trial.Habitats)
        {
            Require(type.Habitats.Any(existing => IsSameHabitat(existing, habitat)), $"{type.Code} has no habitat for {habitat.Biome} and Geography {habitat.Geography?.ToString() ?? "any"}.");
            Require(trial.Habitats.Count(other => other.Biome == habitat.Biome && other.Geography == habitat.Geography) == 1, $"{type.Code}: the {habitat.Biome} habitat is changed twice.");
            Require(habitat.MaximumQuantity is null || habitat.MaximumQuantity > ScaledAmount.Zero, $"{type.Code}: a habitat's maximum quantity must be above 0.");
            Require(habitat.GrowthPercentage is null or (>= 0 and <= 1), $"{type.Code}: a habitat's growth must be from 0 to 1.");
        }

        return type with
        {
            Yields =
            [
                .. type.Yields.Select(yield => trial.AmountPerUnitByAssetId.TryGetValue(yield.AssetId, out ScaledAmount amount) ? yield with { AmountPerUnit = amount.RawValue } : yield)
            ],
            Habitats =
            [
                .. type.Habitats.Select(habitat => trial.Habitats.FirstOrDefault(change => IsSameHabitat(habitat, change)) is FoodSimulationHabitatTrial change
                    ? habitat with { MaximumQuantity = change.MaximumQuantity?.RawValue ?? habitat.MaximumQuantity, GrowthPercentage = change.GrowthPercentage ?? habitat.GrowthPercentage }
                    : habitat)
            ]
        };
    }

    private static bool IsSameHabitat(RenewableHabitat habitat, FoodSimulationHabitatTrial trial)
    {
        return habitat.BiomeTypeId == trial.Biome && habitat.CampaignMapGeographyTypeId == trial.Geography;
    }

    private static FoodSimulationRules ApplyRules(FoodSimulationRules rules, FoodSimulationTrial trial)
    {
        var altered = new FoodSimulationRules
        {
            FoodPerNewPerson = trial.FoodPerNewPerson ?? rules.FoodPerNewPerson,
            GrowthRatePerThousand = trial.GrowthRatePerThousand ?? rules.GrowthRatePerThousand,
            StarvationSeverityPerThousand = trial.StarvationSeverityPerThousand ?? rules.StarvationSeverityPerThousand,
            Rations = new RationEffectValues(
                ProductivityPerThousand: Override(rules.Rations.ProductivityPerThousand, trial.ProductivityPerThousand),
                FertilityPerThousand: Override(rules.Rations.FertilityPerThousand, trial.FertilityPerThousand)),
            Rivers = new RiverBonusValues(trial.RiverPercentPerEdge ?? rules.Rivers.PercentPerEdge),
            StripRates = Override(rules.StripRates, trial.StripRates),
            VillageHealingRate = trial.VillageHealingRate ?? rules.VillageHealingRate,
            WildHealingRate = trial.WildHealingRate ?? rules.WildHealingRate,
            GoldenAgeLengthInRounds = trial.GoldenAgeLengthInRounds ?? rules.GoldenAgeLengthInRounds,
            GoldenAgeGrowthRatePerThousand = trial.GoldenAgeGrowthRatePerThousand ?? rules.GoldenAgeGrowthRatePerThousand,
            GoldenAgeNewcomersPerRound = trial.GoldenAgeNewcomersPerRound ?? rules.GoldenAgeNewcomersPerRound
        };

        IEnumerable<KeyValuePair<Ration, int>> rationChanges = trial.ProductivityPerThousand.Concat(trial.FertilityPerThousand);

        Require(altered.FoodPerNewPerson > 0, "The food per new person must be above 0.");
        Require(altered.GrowthRatePerThousand >= 0 && altered.GoldenAgeGrowthRatePerThousand >= 0, "A growth cap cannot be negative.");
        Require(altered.StarvationSeverityPerThousand is >= 0 and <= RationEffects.PER_THOUSAND, "Starvation severity must be from 0 to 1,000 per thousand.");
        Require(rationChanges.All(entry => Enum.IsDefined(entry.Key) && entry.Value >= 0), "A ration's productivity and fertility cannot be negative.");
        Require(altered.Rivers.PercentPerEdge.RawValue >= 0, "A river bonus cannot be negative.");
        Require(trial.StripRates.All(entry => rules.StripRates.ContainsKey(entry.Key) && entry.Value.RawValue >= 0), "A take rate cannot be negative, and must be for a method a village works.");
        Require(altered.VillageHealingRate is >= 0 and <= 1 && altered.WildHealingRate is >= 0 and <= 1, "A healing rate must be from 0 to 1.");
        Require(altered.GoldenAgeLengthInRounds >= 0 && altered.GoldenAgeNewcomersPerRound >= 0, "A golden age's length and newcomers cannot be negative.");

        return altered;
    }

    private static void ValidateModifiers(FoodSimulationValues values)
    {
        foreach ((int fromRound, YieldModifier modifier) in values.Modifiers.Yields)
        {
            RequireModifier(fromRound, modifier.FlatValue, modifier.PercentValue);

            // The game's own upsert refuses this too, since a bonus never gives a Biome a resource it lacks.
            Require(
                modifier.Biome is not BiomeType biome || (values.Biomes.TryGetValue(biome, out FoodSimulationBiome? target) && target.BaseValues.ContainsKey(modifier.Resource)),
                $"{modifier.Biome} has no {modifier.Resource} for a modifier to change.");
        }

        foreach ((int fromRound, LabourModifier modifier) in values.Modifiers.Labour)
        {
            RequireModifier(fromRound, modifier.FlatValue, modifier.PercentValue);
            Require(modifier.Biome is not BiomeType biome || values.Biomes.ContainsKey(biome), $"The values hold no Biome {modifier.Biome}.");
        }

        foreach ((int fromRound, ExtractionModifier modifier) in values.Modifiers.Extraction)
        {
            RequireModifier(fromRound, modifier.FlatValue, modifier.PercentValue);
            Require(modifier.Method is null || values.Rules.StripRates.ContainsKey(modifier.Method.Value), $"A village does not work patches by {modifier.Method}.");
        }

        foreach ((int fromRound, PatchYieldBonus bonus) in values.Modifiers.PatchYields)
        {
            Require(fromRound > 0, "A modifier must arrive in Round 1 or later.");
            Require(bonus.MaximumBonus > 0, "A patch yield bonus must be above 0.");
            Require(values.MapResourceTypes.TryGetValue(bonus.MapResourceTypeId, out FoodSimulationMapResourceType? type), $"The values hold no renewable MapResource type Id {bonus.MapResourceTypeId}.");
            Require(type!.IsDistribution == false && values.Rules.StripRates.ContainsKey(type.ExtractionMethod), $"{type.Code} gets no yield bonus.");
        }
    }

    private static void RequireModifier(int fromRound, long flatValue, long percentValue)
    {
        Require(fromRound > 0, "A modifier must arrive in Round 1 or later.");
        Require(flatValue != 0 || percentValue != 0, "A modifier needs a flat or a percentage part.");
    }

    private static Dictionary<TKey, TValue> Override<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> current, IReadOnlyDictionary<TKey, TValue> changes)
        where TKey : notnull
    {
        var altered = new Dictionary<TKey, TValue>(current);

        foreach ((TKey key, TValue value) in changes)
        {
            altered[key] = value;
        }

        return altered;
    }

    private static Dictionary<TKey, TValue> Override<TKey, TValue, TChange>(
        IReadOnlyDictionary<TKey, TValue> current,
        IReadOnlyDictionary<TKey, TChange> changes,
        string keyName,
        Func<TKey, TValue, TChange, TValue> apply)
        where TKey : notnull
    {
        var altered = new Dictionary<TKey, TValue>(current);

        foreach ((TKey key, TChange change) in changes)
        {
            Require(current.ContainsKey(key), $"The values hold no {keyName} {key}.");

            altered[key] = apply(key, current[key], change);
        }

        return altered;
    }

    private static void Require(bool isValid, string message)
    {
        if (isValid == false)
        {
            throw new ArgumentException(message);
        }
    }
}
