using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.FoodSimulator.CompareFoodSimulation;
using AscendantEmpire.BackendContracts.FoodSimulator.GetFoodSimulatorValues;

namespace AscendantEmpire.Application.Features.FoodSimulator.Services;

/// <summary>
/// Turns the food simulation's scaled figures into the plain amounts and percentages the page shows, and back.
/// </summary>
/// <remarks>
/// Only converts units. Whether a figure can be played with is for <see cref="FoodSimulation"/> and <see cref="FoodSimulationTrialApplier"/> to say.
/// </remarks>
internal static class FoodSimulatorMapper
{
    private const decimal _PERCENT = 100m;
    private const decimal _PER_THOUSAND_PER_PERCENT = RationEffects.PER_THOUSAND / _PERCENT;

    public static FoodSimulatorValues ToContract(FoodSimulationValues values)
    {
        FoodSimulationRules rules = values.Rules;

        return new FoodSimulatorValues
        {
            MaxRounds = FoodSimulation.MAX_ROUNDS,
            SettlerSpawnSize = values.Settler.SpawnSize,
            SchedulableTechnologyIds = [.. values.YieldModifiersByTechnologyId.Keys.Union(values.PatchYieldBonusesByTechnologyId.Keys)],
            Biomes = [.. values.Biomes.Select(entry => new FoodSimulatorBiome
            {
                BiomeType = entry.Key,
                RegenerationPercent = entry.Value.RegenerationPercent * _PERCENT,
                LabourRequirement = entry.Value.LabourRequirement,
                BaseYields = [.. entry.Value.BaseValues.Select(yield => new FoodSimulatorBaseYield(yield.Key, yield.Value.ToDecimal()))]
            })],
            MapResourceTypes = [.. values.MapResourceTypes.Values.Select(type => new FoodSimulatorMapResourceType
            {
                Id = type.Id,
                Code = type.Code,
                IsDistribution = type.IsDistribution,
                Yields = [.. type.Yields.Select(yield => new FoodSimulatorAssetYield(yield.AssetId, ScaledAmount.FromRaw(yield.AmountPerUnit).ToDecimal()))],
                Habitats = [.. type.Habitats.Select(habitat => new FoodSimulatorHabitat
                {
                    BiomeType = habitat.BiomeTypeId,
                    GeographyType = habitat.CampaignMapGeographyTypeId,
                    MaximumQuantity = ScaledAmount.FromRaw(habitat.MaximumQuantity).ToDecimal(),
                    GrowthPercent = habitat.GrowthPercentage * _PERCENT
                })]
            })],
            VillageBuildPoints = values.VillageBuildPoints.ToDecimal(),
            FoodPerNewPerson = rules.FoodPerNewPerson,
            GrowthCapPercent = rules.GrowthRatePerThousand / _PER_THOUSAND_PER_PERCENT,
            StarvationSeverityPercent = rules.StarvationSeverityPerThousand / _PER_THOUSAND_PER_PERCENT,
            Rations = [.. rules.Rations.ProductivityPerThousand.Select(entry => new FoodSimulatorRation
            {
                Ration = entry.Key,
                ProductivityPercent = entry.Value / _PER_THOUSAND_PER_PERCENT,
                FertilityPercent = rules.Rations.FertilityPerThousand[entry.Key] / _PER_THOUSAND_PER_PERCENT
            })],
            RiverPercentPerEdge = rules.Rivers.PercentPerEdge.ToPercent(),
            TakeRates = [.. rules.StripRates.Select(entry => new FoodSimulatorTakeRate(entry.Key, entry.Value.ToPercent()))],
            VillageHealingPercent = rules.VillageHealingRate * _PERCENT,
            WildHealingPercent = rules.WildHealingRate * _PERCENT,
            GoldenAgeLengthInRounds = rules.GoldenAgeLengthInRounds,
            GoldenAgeGrowthCapPercent = rules.GoldenAgeGrowthRatePerThousand / _PER_THOUSAND_PER_PERCENT,
            GoldenAgeNewcomersPerRound = rules.GoldenAgeNewcomersPerRound
        };
    }

    public static FoodSimulationComparisonResult ToContract(FoodSimulationComparison comparison)
    {
        return new FoodSimulationComparisonResult(Current: ToContract(comparison.Current), Trial: ToContract(comparison.Trial));
    }

    public static FoodSimulationScenario ToScenario(FoodSimulationScenarioDto scenario)
    {
        return new FoodSimulationScenario
        {
            StartingTroops = scenario.StartingTroops,
            StartingForage = ScaledAmount.FromDecimal(scenario.StartingForage),
            FoundingTile = ToTile(scenario.FoundingTile),
            SurroundingTiles = [.. scenario.SurroundingTiles.Select(ToTile)],
            FoundOnRound = scenario.FoundOnRound,
            MovesUntilFounding = scenario.MovesUntilFounding,
            MovementLeftWhenFounding = ScaledPercent.FromPercent(scenario.MovementLeftWhenFoundingPercent),
            HasGoldenAge = scenario.HasGoldenAge,
            ForceRation = scenario.ForceRation,
            CivilianRation = scenario.CivilianRation,
            Technologies = [.. scenario.Technologies.Select(technology => new FoodSimulationTechnology(technology.TechnologyId, technology.FromRound))],
            Rounds = scenario.Rounds
        };
    }

    public static FoodSimulationTrial ToTrial(FoodSimulationTrialDto trial)
    {
        return new FoodSimulationTrial
        {
            Biomes = trial.Biomes.ToDictionary(biome => biome.BiomeType, biome => new FoodSimulationBiomeTrial
            {
                BaseValues = biome.BaseYields.ToDictionary(yield => yield.Resource, yield => ScaledAmount.FromDecimal(yield.Amount)),
                RegenerationPercent = biome.RegenerationPercent / _PERCENT,
                LabourRequirement = biome.LabourRequirement
            }),
            MapResourceTypes = trial.MapResourceTypes.ToDictionary(type => type.MapResourceTypeId, type => new FoodSimulationMapResourceTrial
            {
                AmountPerUnitByAssetId = type.AmountsPerUnit.ToDictionary(amount => amount.AssetId, amount => ScaledAmount.FromDecimal(amount.Amount)),
                Habitats = [.. type.Habitats.Select(habitat => new FoodSimulationHabitatTrial(habitat.BiomeType, habitat.GeographyType)
                {
                    MaximumQuantity = ToAmount(habitat.MaximumQuantity),
                    GrowthPercentage = habitat.GrowthPercent / _PERCENT
                })]
            }),
            VillageBuildPoints = ToAmount(trial.VillageBuildPoints),
            FoodPerNewPerson = trial.FoodPerNewPerson,
            GrowthRatePerThousand = ToPerThousand(trial.GrowthCapPercent),
            StarvationSeverityPerThousand = ToPerThousand(trial.StarvationSeverityPercent),
            ProductivityPerThousand = trial.Rations.Where(ration => ration.ProductivityPercent is not null).ToDictionary(ration => ration.Ration, ration => ToPerThousand(ration.ProductivityPercent)!.Value),
            FertilityPerThousand = trial.Rations.Where(ration => ration.FertilityPercent is not null).ToDictionary(ration => ration.Ration, ration => ToPerThousand(ration.FertilityPercent)!.Value),
            RiverPercentPerEdge = trial.RiverPercentPerEdge is decimal riverPercent ? ScaledPercent.FromPercent(riverPercent) : null,
            StripRates = trial.TakeRates.ToDictionary(rate => rate.Method, rate => ScaledPercent.FromPercent(rate.Percent)),
            VillageHealingRate = trial.VillageHealingPercent / _PERCENT,
            WildHealingRate = trial.WildHealingPercent / _PERCENT,
            GoldenAgeLengthInRounds = trial.GoldenAgeLengthInRounds,
            GoldenAgeGrowthRatePerThousand = ToPerThousand(trial.GoldenAgeGrowthCapPercent),
            GoldenAgeNewcomersPerRound = trial.GoldenAgeNewcomersPerRound,
            Modifiers = new FoodSimulationModifierSchedule
            {
                Yields = [.. trial.YieldModifiers.Select(modifier => new FoodSimulationArrival<YieldModifier>(
                    modifier.FromRound,
                    new YieldModifier(modifier.Resource, modifier.Biome, ScaledAmount.FromDecimal(modifier.Flat).RawValue, ScaledPercent.FromPercent(modifier.Percent).RawValue)))],
                Labour = [.. trial.LabourModifiers.Select(modifier => new FoodSimulationArrival<LabourModifier>(
                    modifier.FromRound,
                    new LabourModifier(modifier.Biome, ScaledAmount.FromDecimal(modifier.Flat).RawValue, ScaledPercent.FromPercent(modifier.Percent).RawValue)))],
                Extraction = [.. trial.TakeRateModifiers.Select(modifier => new FoodSimulationArrival<ExtractionModifier>(
                    modifier.FromRound,
                    new ExtractionModifier(modifier.Method, ScaledPercent.FromPercent(modifier.Flat).RawValue, ScaledPercent.FromPercent(modifier.Percent).RawValue)))],
                PatchYields = [.. trial.PatchYieldModifiers.Select(modifier => new FoodSimulationArrival<PatchYieldBonus>(
                    modifier.FromRound,
                    new PatchYieldBonus(modifier.MapResourceTypeId, modifier.Biome, modifier.Geography, ScaledPercent.FromPercent(modifier.MaximumBonusPercent).RawValue)))]
            }
        };
    }

    private static FoodSimulationTile ToTile(FoodSimulationTileDto tile)
    {
        return new FoodSimulationTile(tile.Biome)
        {
            Geography = tile.Geography,
            Rivers = tile.Rivers,
            Patches = [.. tile.Patches.Select(patch => new FoodSimulationPatch(patch.MapResourceTypeId)
            {
                Quantity = ScaledAmount.FromDecimal(patch.Quantity),
                AmountByAssetId = patch.Amounts.ToDictionary(amount => amount.AssetId, amount => ScaledAmount.FromDecimal(amount.Amount))
            })]
        };
    }

    private static FoodSimulationRunResult ToContract(FoodSimulationResult result)
    {
        return new FoodSimulationRunResult
        {
            Outcome = result.Outcome,
            VillageFinishedOnRound = result.VillageFinishedOnRound,
            Rounds = [.. result.Rounds.Select(round => new FoodSimulationRoundResult
            {
                RoundNumber = round.RoundNumber,
                Healthy = round.Healthy,
                Injured = round.Injured,
                Deaths = round.Deaths,
                Births = round.Births,
                Healed = round.Healed,
                Joined = round.Joined,
                FoodEaten = round.FoodEaten.ToDecimal(),
                FoodProduced = round.FoodProduced.ToDecimal(),
                FoodWasted = round.FoodWasted.ToDecimal(),
                FoodHeld = round.FoodHeld.ToDecimal(),
                Surplus = round.Surplus?.ToDecimal(),
                SpareWorkers = round.SpareWorkers,
                TilesWorked = round.TilesWorked,
                BuildProgress = round.BuildProgress.ToDecimal()
            })]
        };
    }

    private static ScaledAmount? ToAmount(decimal? amount)
    {
        return amount is decimal value ? ScaledAmount.FromDecimal(value) : null;
    }

    private static int? ToPerThousand(decimal? percent)
    {
        return percent is decimal value ? (int)Math.Round(value * _PER_THOUSAND_PER_PERCENT, MidpointRounding.AwayFromZero) : null;
    }
}
