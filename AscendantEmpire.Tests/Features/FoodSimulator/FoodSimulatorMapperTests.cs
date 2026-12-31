using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.FoodSimulator.CompareFoodSimulation;
using AscendantEmpire.BackendContracts.FoodSimulator.GetFoodSimulatorValues;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.FoodSimulator;

/// <summary>
/// Tests for <see cref="FoodSimulatorMapper"/>: that the page's plain figures reach the simulation whole and in the right units.
/// </summary>
[TestFixture]
internal class FoodSimulatorMapperTests
{
    [Test, Description("Every figure and modifier the page can send reaches the trial at its own scale; one left out would be ignored without a word.")]
    public void ShouldPassOnEveryTrialFigure()
    {
        FoodSimulationTrial trial = FoodSimulatorMapper.ToTrial(new FoodSimulationTrialDto
        {
            Biomes = [new FoodSimulationBiomeTrialDto { BiomeType = BiomeType.Forest, RegenerationPercent = 12.5m, LabourRequirement = 41, BaseYields = [new(TileResource.Hunt, 2.5m)] }],
            MapResourceTypes =
            [
                new FoodSimulationMapResourceTrialDto
                {
                    MapResourceTypeId = 3,
                    AmountsPerUnit = [new(4, 1.5m)],
                    Habitats = [new FoodSimulationHabitatTrialDto { BiomeType = BiomeType.Forest, GeographyType = CampaignMapGeographyType.Hilly, MaximumQuantity = 600, GrowthPercent = 7 }]
                }
            ],
            VillageBuildPoints = 700,
            FoodPerNewPerson = 8,
            GrowthCapPercent = 4.5m,
            StarvationSeverityPercent = 33,
            Rations = [new FoodSimulationRationTrialDto { Ration = Ration.Half, ProductivityPercent = 65 }, new FoodSimulationRationTrialDto { Ration = Ration.Full, FertilityPercent = 95 }],
            RiverPercentPerEdge = 15,
            TakeRates = [new(ExtractionMethod.Fell, 18)],
            VillageHealingPercent = 19,
            WildHealingPercent = 21,
            GoldenAgeLengthInRounds = 22,
            GoldenAgeGrowthCapPercent = 23,
            GoldenAgeNewcomersPerRound = 24,
            YieldModifiers = [new(FromRound: 5, TileResource.Fish, BiomeType.Coastal, Flat: 6, Percent: 25)],
            LabourModifiers = [new(FromRound: 6, Biome: null, Flat: -2, Percent: -10)],
            TakeRateModifiers = [new(FromRound: 7, ExtractionMethod.Hunt, Flat: 3, Percent: 30)],
            PatchYieldModifiers = [new(FromRound: 8, MapResourceTypeId: 3, BiomeType.Forest, CampaignMapGeographyType.Hilly, MaximumBonusPercent: 12.5m)]
        });

        FoodSimulationBiomeTrial forest = trial.Biomes[BiomeType.Forest];
        FoodSimulationMapResourceTrial resource = trial.MapResourceTypes[3];
        var expectedHabitat = new FoodSimulationHabitatTrial(BiomeType.Forest, CampaignMapGeographyType.Hilly) { MaximumQuantity = ScaledAmount.FromWhole(600), GrowthPercentage = 0.07m };

        using (Assert.EnterMultipleScope())
        {
            Assert.That((forest.RegenerationPercent, forest.LabourRequirement, forest.BaseValues[TileResource.Hunt].RawValue), Is.EqualTo((0.125m, 41, 2_500)));
            Assert.That(resource.AmountPerUnitByAssetId[4].RawValue, Is.EqualTo(1_500));
            Assert.That(resource.Habitats, Is.EqualTo(new[] { expectedHabitat }));
            Assert.That((trial.VillageBuildPoints, trial.FoodPerNewPerson), Is.EqualTo((ScaledAmount.FromWhole(700), 8L)));
            Assert.That((trial.GrowthRatePerThousand, trial.StarvationSeverityPerThousand), Is.EqualTo((45, 330L)));
            Assert.That(trial.ProductivityPerThousand, Is.EquivalentTo(new Dictionary<Ration, int> { [Ration.Half] = 650 }));
            Assert.That(trial.FertilityPerThousand, Is.EquivalentTo(new Dictionary<Ration, int> { [Ration.Full] = 950 }));
            Assert.That(trial.RiverPercentPerEdge, Is.EqualTo(ScaledPercent.FromWholePercent(15)));
            Assert.That(trial.StripRates[ExtractionMethod.Fell], Is.EqualTo(ScaledPercent.FromWholePercent(18)));
            Assert.That((trial.VillageHealingRate, trial.WildHealingRate), Is.EqualTo((0.19m, 0.21m)));
            Assert.That((trial.GoldenAgeLengthInRounds, trial.GoldenAgeGrowthRatePerThousand, trial.GoldenAgeNewcomersPerRound), Is.EqualTo((22, 230, 24)));
            Assert.That(trial.Modifiers.Yields.Single(), Is.EqualTo(new FoodSimulationArrival<YieldModifier>(5, new(TileResource.Fish, BiomeType.Coastal, FlatValue: 6_000, PercentValue: 250))));
            Assert.That(trial.Modifiers.Labour.Single(), Is.EqualTo(new FoodSimulationArrival<LabourModifier>(6, new(Biome: null, FlatValue: -2_000, PercentValue: -100))));
            Assert.That(trial.Modifiers.Extraction.Single(), Is.EqualTo(new FoodSimulationArrival<ExtractionModifier>(7, new(ExtractionMethod.Hunt, FlatValue: 30, PercentValue: 300))));
            Assert.That(
                trial.Modifiers.PatchYields.Single(),
                Is.EqualTo(new FoodSimulationArrival<PatchYieldBonus>(8, new(MapResourceTypeId: 3, BiomeType.Forest, CampaignMapGeographyType.Hilly, MaximumBonus: 125))));
        }
    }

    [Test, Description("Sending every current figure straight back as a trial changes nothing, so what the page shows and what it sends are in the same units.")]
    public void ShouldChangeNothingWhenTheCurrentFiguresAreSentBack()
    {
        FoodSimulationValues values = FoodSimulationTests.BuildTrialValues();
        FoodSimulatorValues shown = FoodSimulatorMapper.ToContract(values);

        FoodSimulationTrial trial = FoodSimulatorMapper.ToTrial(new FoodSimulationTrialDto
        {
            Biomes = [.. shown.Biomes.Select(biome => new FoodSimulationBiomeTrialDto
            {
                BiomeType = biome.BiomeType,
                RegenerationPercent = biome.RegenerationPercent,
                LabourRequirement = biome.LabourRequirement,
                BaseYields = [.. biome.BaseYields.Select(baseYield => new FoodSimulationBaseYieldDto(baseYield.Resource, baseYield.Amount))]
            })],
            MapResourceTypes = [.. shown.MapResourceTypes.Select(type => new FoodSimulationMapResourceTrialDto
            {
                MapResourceTypeId = type.Id,
                AmountsPerUnit = [.. type.Yields.Select(assetYield => new FoodSimulationAssetAmountDto(assetYield.AssetId, assetYield.AmountPerUnit))],
                Habitats = [.. type.Habitats.Select(habitat => new FoodSimulationHabitatTrialDto
                {
                    BiomeType = habitat.BiomeType,
                    GeographyType = habitat.GeographyType,
                    MaximumQuantity = habitat.MaximumQuantity,
                    GrowthPercent = habitat.GrowthPercent
                })]
            })],
            VillageBuildPoints = shown.VillageBuildPoints,
            FoodPerNewPerson = (long)shown.FoodPerNewPerson,
            GrowthCapPercent = shown.GrowthCapPercent,
            StarvationSeverityPercent = shown.StarvationSeverityPercent,
            Rations = [.. shown.Rations.Select(ration => new FoodSimulationRationTrialDto
            {
                Ration = ration.Ration,
                ProductivityPercent = ration.ProductivityPercent,
                FertilityPercent = ration.FertilityPercent
            })],
            RiverPercentPerEdge = shown.RiverPercentPerEdge,
            TakeRates = [.. shown.TakeRates.Select(rate => new FoodSimulationTakeRateTrialDto(rate.Method, rate.Percent))],
            VillageHealingPercent = shown.VillageHealingPercent,
            WildHealingPercent = shown.WildHealingPercent,
            GoldenAgeLengthInRounds = shown.GoldenAgeLengthInRounds,
            GoldenAgeGrowthCapPercent = shown.GoldenAgeGrowthCapPercent,
            GoldenAgeNewcomersPerRound = shown.GoldenAgeNewcomersPerRound
        });

        FoodSimulationComparison comparison = FoodSimulation.Compare(FoodSimulationTests.BuildTrialScenario(), values, trial);

        Assert.That(comparison.Trial.Rounds, Is.EqualTo(comparison.Current.Rounds));
    }
}
