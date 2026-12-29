using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.Tests.Features.FoodSimulator;

/// <summary>
/// Tests for <see cref="FoodSimulation"/>: how a run ends, and what each part of a scenario changes.
/// </summary>
/// <remarks>
/// No database, since the simulation takes plain values. That a Round plays out as the game would play it is <see cref="FoodSimulationParityTests"/>' to say, so
/// nothing here repeats it. One troop does one build point a Turn and eats one ration.
/// </remarks>
[TestFixture]
internal class FoodSimulationTests
{
    private const int _FORAGE_ASSET_ID = 1;
    private const int _BERRIES_ASSET_ID = 2;
    private const int _BERRIES_TYPE_ID = 10;
    private const int _TROOPS = 100;

    /// <summary>More Forage than a hundred people eat in any run here.</summary>
    private static readonly ScaledAmount _AMPLE_FORAGE = ScaledAmount.FromWhole(10_000);

    private static int MinimumToFound => SettlementTierRules.For(SettlementTier.Village)!.MinimumTroops;

    [Test, Description("A Settler below the village minimum on its founding Turn ends the run there, keeping the Rounds it had already played.")]
    public void ShouldEndTheRunWhenTheSettlerIsTooSmallToFound()
    {
        FoodSimulationResult result = FoodSimulation.Run(BuildScenario() with { StartingTroops = MinimumToFound - 1, FoundOnRound = 3 }, BuildValues());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Outcome, Is.EqualTo(FoodSimulationOutcome.TooFewToFound));
            Assert.That(result.Rounds.Select(round => round.RoundNumber), Is.EqualTo(new[] { 1, 2 }));
        }
    }

    [Test, Description("The injured count towards the minimum to found, so a Settler whose healthy troops alone would fall short still founds its village.")]
    public void ShouldCountTheInjuredTowardsTheMinimumToFound()
    {
        // Short by five rations a Round, which injures without killing.
        FoodSimulationValues values = BuildValues(grasslandForage: MinimumToFound - 5);
        FoodSimulationScenario scenario = BuildScenario() with { StartingTroops = MinimumToFound, StartingForage = ScaledAmount.Zero, FoundOnRound = 2, MovesUntilFounding = true, Rounds = 2 };

        FoodSimulationResult result = FoodSimulation.Run(scenario, values);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Rounds[0].Healthy, Is.LessThan(MinimumToFound));
            Assert.That(result.Rounds[1].BuildProgress, Is.GreaterThan(ScaledAmount.Zero));
        }
    }

    [Test, Description("The minimum is only to start a village, so a Settler that starves below it part-way through still finishes.")]
    public void ShouldFinishAVillageWithFewerThanTheMinimumToFound()
    {
        FoodSimulationValues values = BuildValues(grasslandForage: 0, villageBuildPoints: MinimumToFound);
        FoodSimulationScenario scenario = BuildScenario() with { StartingTroops = MinimumToFound, StartingForage = ScaledAmount.Zero, Rounds = 5 };

        FoodSimulationResult result = FoodSimulation.Run(scenario, values);

        Assert.That(result.VillageFinishedOnRound, Is.Not.Null);

        FoodSimulationRound finishingRound = result.Rounds.Single(round => round.RoundNumber == result.VillageFinishedOnRound);

        Assert.That(finishingRound.Healthy + finishingRound.Injured, Is.LessThan(MinimumToFound));
    }

    [Test, Description("A village the Settler could not finish within the game's limit is abandoned on the Turn it is founded, with no work done on it.")]
    public void ShouldAbandonAVillageThatWouldTakeTooLong()
    {
        int justTooMuchWork = (_TROOPS * ConstructionRateCalculator.MAX_TURNS_TO_COMPLETE_SETTLEMENT) + 1;

        FoodSimulationResult result = FoodSimulation.Run(BuildScenario(), BuildValues(villageBuildPoints: justTooMuchWork));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Outcome, Is.EqualTo(FoodSimulationOutcome.ConstructionAbandoned));
            Assert.That(result.VillageFinishedOnRound, Is.Null);
            Assert.That(result.Rounds.Single().BuildProgress, Is.EqualTo(ScaledAmount.Zero));
        }
    }

    [Test, Description("A Settler with nothing to eat starves to the last troop, and the run stops on the Round it does.")]
    public void ShouldEndTheRunWhenEverybodyStarves()
    {
        FoodSimulationScenario scenario = BuildScenario() with { StartingForage = ScaledAmount.Zero, FoundOnRound = 500, Rounds = 499 };

        FoodSimulationResult result = FoodSimulation.Run(scenario, BuildValues(grasslandForage: 0));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Outcome, Is.EqualTo(FoodSimulationOutcome.Starved));
            Assert.That(result.Rounds[^1].Healthy + result.Rounds[^1].Injured, Is.Zero);
            Assert.That(result.Rounds.Sum(round => round.Deaths), Is.EqualTo(_TROOPS));
        }
    }

    [Test, Description("Starvation kills the average share of its casualties rather than a rolled one, so two runs can be compared.")]
    public void ShouldKillTheAverageShareOfTheCasualties()
    {
        FoodSimulationScenario scenario = BuildScenario() with { StartingForage = ScaledAmount.Zero, FoundOnRound = 2, Rounds = 1 };
        ScaledAmount need = ScaledAmount.FromWhole(_TROOPS);
        StarvationCasualties expected = StarvationCasualtyCalculator.Calculate(_TROOPS, need, need, StarvationCasualtyCalculator.AVERAGE_DEAD_SHARE_PER_THOUSAND);

        FoodSimulationRound round = FoodSimulation.Run(scenario, BuildValues(grasslandForage: 0)).Rounds.Single();

        Assert.That((round.Deaths, round.Injured), Is.EqualTo((expected.Killed, expected.Wounded)));
    }

    [Test, Description("A Settler that has spent half its movement does half a Turn's work on the Turn it founds, and a full Turn's after that.")]
    public void ShouldDoOnlyTheWorkItsRemainingMovementAllowsOnTheFoundingTurn()
    {
        FoodSimulationScenario scenario = BuildScenario() with { MovementLeftWhenFounding = ScaledPercent.FromWholePercent(50), Rounds = 2 };

        FoodSimulationResult result = FoodSimulation.Run(scenario, BuildValues(villageBuildPoints: _TROOPS * 5));

        Assert.That(result.Rounds.Select(round => round.BuildProgress.ToDecimal()), Is.EqualTo(new[] { _TROOPS * 0.5m, _TROOPS * 1.5m }));
    }

    [TestCase(true, Description = "A travelling Settler finds a tile nobody has fed on every Turn, so it eats as well on the second as on the first.")]
    [TestCase(false, Description = "A Settler waiting on one tile runs it down, so it eats less on the second Turn than on the first.")]
    public void ShouldFeedATravellingSettlerFromAFreshTileEachTurn(bool movesUntilFounding)
    {
        FoodSimulationScenario scenario = BuildScenario() with { StartingForage = ScaledAmount.Zero, MovesUntilFounding = movesUntilFounding, FoundOnRound = 3, Rounds = 2 };

        FoodSimulationResult result = FoodSimulation.Run(scenario, BuildValues(grasslandForage: 50));

        Assert.That(result.Rounds[1].FoodEaten == result.Rounds[0].FoodEaten, Is.EqualTo(movesUntilFounding));
    }

    [Test, Description("Turning the golden age off leaves everything else the same but brings no newcomers and a smaller village, which is what makes the two worth comparing.")]
    public void ShouldLeaveOutTheGoldenAgeWhenTheScenarioSaysSo()
    {
        FoodSimulationValues values = BuildValues();

        FoodSimulationResult with = FoodSimulation.Run(BuildScenario(), values);
        FoodSimulationResult without = FoodSimulation.Run(BuildScenario() with { HasGoldenAge = false }, values);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(without.VillageFinishedOnRound, Is.EqualTo(with.VillageFinishedOnRound));
            Assert.That(with.Rounds.Sum(round => round.Joined), Is.GreaterThan(0));
            Assert.That(without.Rounds.Sum(round => round.Joined), Is.Zero);
            Assert.That(without.Rounds[^1].Healthy, Is.LessThan(with.Rounds[^1].Healthy));
        }
    }

    [Test, Description("Each ration applies only to its own people: the Force's to the Settler's meals and the civilians' to the village's.")]
    public void ShouldFeedForcesAndCiviliansOnTheirOwnRations()
    {
        FoodSimulationScenario scenario = BuildScenario() with { ForceRation = Ration.Half, CivilianRation = Ration.Quarter, HasGoldenAge = false };

        FoodSimulationResult result = FoodSimulation.Run(scenario, BuildValues());

        FoodSimulationRound settlerRound = result.Rounds[0];
        FoodSimulationRound villageRound = result.Rounds.First(round => round.RoundNumber > result.VillageFinishedOnRound);

        Assert.That((settlerRound.FoodEaten.ToDecimal(), villageRound.FoodEaten.ToDecimal()), Is.EqualTo((_TROOPS * 0.5m, _TROOPS * 0.25m)));
    }

    [Test, Description("A patch stripped to nothing stays empty, since the simulation leaves out the reseeding the game rolls for.")]
    public void ShouldLeaveAnExhaustedPatchEmpty()
    {
        FoodSimulationScenario scenario = BuildScenario() with
        {
            FoundingTile = new FoodSimulationTile(BiomeType.Grassland) { Patches = [new FoodSimulationPatch(_BERRIES_TYPE_ID) { Quantity = ScaledAmount.FromWhole(400) }] },
            HasGoldenAge = false,
            Rounds = 12
        };

        FoodSimulationResult result = FoodSimulation.Run(scenario, BuildValues(grasslandForage: 200));

        // One tile, so once the berries are gone the harvest is the tile's own yield and nothing more.
        FoodSimulationRound[] harvests = [.. result.Rounds.Where(round => round.FoodProduced > ScaledAmount.Zero)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(harvests[0].FoodProduced, Is.GreaterThan(ScaledAmount.FromWhole(200)));
            Assert.That(harvests[^1].FoodProduced, Is.EqualTo(ScaledAmount.FromWhole(200)));
        }
    }

    [Test, Description("A scenario the game would never allow, or that names something the values do not hold, is refused rather than simulated wrongly.")]
    public void ShouldRefuseAScenarioThatCannotBePlayed()
    {
        FoodSimulationValues values = BuildValues();

        FoodSimulationScenario onWater = BuildScenario() with { FoundingTile = new FoodSimulationTile(BiomeType.Ocean) };
        FoodSimulationScenario unknownBiome = BuildScenario() with { FoundingTile = new FoodSimulationTile(BiomeType.Tundra) };
        FoodSimulationScenario unknownPatch = BuildScenario() with { FoundingTile = new FoodSimulationTile(BiomeType.Grassland) { Patches = [new FoodSimulationPatch(999)] } };
        FoodSimulationScenario noMovement = BuildScenario() with { MovementLeftWhenFounding = ScaledPercent.Zero };

        using (Assert.EnterMultipleScope())
        {
            foreach (FoodSimulationScenario scenario in new[] { onWater, unknownBiome, unknownPatch, noMovement })
            {
                Assert.That(() => FoodSimulation.Run(scenario, values), Throws.ArgumentException);
            }
        }
    }

    /// <summary>
    /// A well-supplied Settler founding at once on a village of one tile.
    /// </summary>
    private static FoodSimulationScenario BuildScenario()
    {
        return new FoodSimulationScenario
        {
            StartingTroops = _TROOPS,
            StartingForage = _AMPLE_FORAGE,
            FoundingTile = new FoodSimulationTile(BiomeType.Grassland),
            SurroundingTiles = [],
            Rounds = 10
        };
    }

    private static FoodSimulationValues BuildValues(int grasslandForage = 500, int villageBuildPoints = _TROOPS * 2)
    {
        var diet = new FoodSimulationDiet(ScaledAmount.FromWhole(1), new Dictionary<int, long> { [_FORAGE_ASSET_ID] = ScaledAmount.Scale, [_BERRIES_ASSET_ID] = ScaledAmount.Scale });

        return new FoodSimulationValues
        {
            Biomes = new Dictionary<BiomeType, FoodSimulationBiome>
            {
                [BiomeType.Grassland] = new(
                    IsWater: false,
                    RegenerationPercent: 0.1m,
                    LabourRequirement: 40,
                    new Dictionary<TileResource, ScaledAmount> { [TileResource.Forage] = ScaledAmount.FromWhole(grasslandForage) }),
                [BiomeType.Ocean] = new(IsWater: true, RegenerationPercent: 0.1m, LabourRequirement: 40, new Dictionary<TileResource, ScaledAmount>())
            },
            WaterGeographies = new HashSet<CampaignMapGeographyType> { CampaignMapGeographyType.DeepWater },
            SustenanceAssetIds = new Dictionary<SustenanceResource, int> { [SustenanceResource.Forage] = _FORAGE_ASSET_ID },
            MaterialAssetIds = new Dictionary<MaterialResource, int>(),
            StorageClassIdByBankableAssetId = new Dictionary<int, int> { [_FORAGE_ASSET_ID] = 1, [_BERRIES_ASSET_ID] = 1 },
            MapResourceTypes = new Dictionary<int, FoodSimulationMapResourceType>
            {
                [_BERRIES_TYPE_ID] = new(
                    _BERRIES_TYPE_ID,
                    "berries",
                    ExtractionMethod.Gather,
                    IsDistribution: false,
                    [new FoodSimulationYield(_BERRIES_ASSET_ID, ScaledAmount.Scale, IsEnabledByDefault: true)],
                    [new RenewableHabitat { MapResourceTypeId = _BERRIES_TYPE_ID, BiomeTypeId = BiomeType.Grassland, MaximumQuantity = 1_000_000, GrowthPercentage = 0.1m }])
            },
            CivilianDiet = diet,
            Settler = new FoodSimulationSettler(Power: ScaledAmount.FromWhole(1), CampaignMovementPoints: ScaledAmount.FromWhole(2), diet),
            VillageBuildPoints = ScaledAmount.FromWhole(villageBuildPoints)
        };
    }
}
