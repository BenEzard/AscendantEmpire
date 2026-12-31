using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.FoodSimulator;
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
    private const int _FISH_ASSET_ID = 3;
    private const int _TECHNOLOGY_ID = 50;
    private const int _TROOPS = 100;

    /// <summary>More Forage than a hundred people eat in any run here.</summary>
    private static readonly ScaledAmount _AMPLE_FORAGE = ScaledAmount.FromWhole(10_000);

    private static int MinimumToFound => SettlementTierRules.For(SettlementTier.Village)!.MinimumTroops;

    /// <summary>One change to each trial value and each kind of modifier, all of which <see cref="BuildTrialScenario"/> has a use for.</summary>
    private static IEnumerable<TestCaseData> EveryTrialValue()
    {
        const int MODIFIER_ROUND = 8;
        var half = new Dictionary<Ration, int> { [Ration.Half] = 100 };

        (string Name, FoodSimulationTrial Trial)[] trials =
        [
            ("Biome yield", ChangeGrassland(new FoodSimulationBiomeTrial { BaseValues = new Dictionary<TileResource, ScaledAmount> { [TileResource.Forage] = ScaledAmount.FromWhole(300) } })),
            ("River Fish", ChangeGrassland(new FoodSimulationBiomeTrial { BaseValues = new Dictionary<TileResource, ScaledAmount> { [TileResource.RiverFish] = ScaledAmount.FromWhole(60) } })),
            ("Regeneration Percent", ChangeGrassland(new FoodSimulationBiomeTrial { RegenerationPercent = 1m })),
            ("Labour requirement", ChangeGrassland(new FoodSimulationBiomeTrial { LabourRequirement = 90 })),
            ("MapResource yield", ChangeBerries(new FoodSimulationMapResourceTrial { AmountPerUnitByAssetId = new Dictionary<int, ScaledAmount> { [_BERRIES_ASSET_ID] = ScaledAmount.FromWhole(2) } })),
            ("MapResource ceiling", ChangeBerries(new FoodSimulationMapResourceTrial { Habitats = [new(BiomeType.Grassland, Geography: null) { MaximumQuantity = ScaledAmount.FromWhole(500) }] })),
            ("MapResource growth", ChangeBerries(new FoodSimulationMapResourceTrial { Habitats = [new(BiomeType.Grassland, Geography: null) { GrowthPercentage = 0.5m }] })),
            ("Village build points", new FoodSimulationTrial { VillageBuildPoints = ScaledAmount.FromWhole(_TROOPS * 2) }),
            ("Food per new person", new FoodSimulationTrial { FoodPerNewPerson = 1_000 }),
            ("Growth cap", new FoodSimulationTrial { GrowthRatePerThousand = 200 }),
            ("Starvation severity", new FoodSimulationTrial { StarvationSeverityPerThousand = 1_000 }),
            ("Ration productivity", new FoodSimulationTrial { ProductivityPerThousand = half }),
            ("Ration fertility", new FoodSimulationTrial { FertilityPerThousand = half }),
            ("River percentage", new FoodSimulationTrial { RiverPercentPerEdge = ScaledPercent.FromWholePercent(50) }),
            ("Take rate", new FoodSimulationTrial { StripRates = new Dictionary<ExtractionMethod, ScaledPercent> { [ExtractionMethod.Gather] = ScaledPercent.FromWholePercent(1) } }),
            ("Village healing", new FoodSimulationTrial { VillageHealingRate = 1m }),
            ("Wild healing", new FoodSimulationTrial { WildHealingRate = 1m }),
            ("Golden age length", new FoodSimulationTrial { GoldenAgeLengthInRounds = 2 }),
            ("Golden age growth cap", new FoodSimulationTrial { GoldenAgeGrowthRatePerThousand = 200 }),
            ("Golden age newcomers", new FoodSimulationTrial { GoldenAgeNewcomersPerRound = 0 }),
            ("Yield modifier", new FoodSimulationTrial { Modifiers = new() { Yields = [new(MODIFIER_ROUND, new YieldModifier(TileResource.Forage, BiomeType.Grassland, FlatValue: 0, PercentValue: 500))] } }),
            ("Labour modifier", new FoodSimulationTrial { Modifiers = new() { Labour = [new(MODIFIER_ROUND, new LabourModifier(Biome: null, FlatValue: 0, PercentValue: -500))] } }),
            ("Extraction modifier", new FoodSimulationTrial { Modifiers = new() { Extraction = [new(MODIFIER_ROUND, new ExtractionModifier(ExtractionMethod.Gather, FlatValue: 0, PercentValue: 500))] } }),
            ("Patch yield bonus", new FoodSimulationTrial { Modifiers = new() { PatchYields = [new(MODIFIER_ROUND, new PatchYieldBonus(_BERRIES_TYPE_ID, Biome: null, Geography: null, MaximumBonus: 500))] } })
        ];

        return trials.Select(entry => new TestCaseData(entry.Trial).SetArgDisplayNames(entry.Name));
    }

    [TestCaseSource(nameof(EveryTrialValue)), Description("Every trial value reaches the trial run and leaves the current one alone; one the simulation forgot to pass on would silently do nothing.")]
    public void ShouldChangeOnlyTheTrialRun(FoodSimulationTrial trial)
    {
        FoodSimulationValues values = BuildTrialValues();
        FoodSimulationResult untouched = FoodSimulation.Run(BuildTrialScenario(), values);

        FoodSimulationComparison comparison = FoodSimulation.Compare(BuildTrialScenario(), values, trial);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(comparison.Current.Rounds, Is.EqualTo(untouched.Rounds));
            Assert.That(comparison.Trial.Rounds, Is.Not.EqualTo(untouched.Rounds));
        }
    }

    [Test, Description("With nothing overridden the two sides are the same, scheduled technology included, because a real technology is part of the game as it stands.")]
    public void ShouldGiveTheSameResultOnBothSidesWithoutOverrides()
    {
        FoodSimulationScenario scenario = BuildTrialScenario() with { Technologies = [new FoodSimulationTechnology(_TECHNOLOGY_ID, FromRound: 9)] };

        FoodSimulationComparison comparison = FoodSimulation.Compare(scenario, BuildTrialValues(), new FoodSimulationTrial());

        Assert.That(comparison.Trial.Rounds, Is.EqualTo(comparison.Current.Rounds));
    }

    [Test, Description("A technology's bonus, to a tile's yield or to a patch's, counts from the harvest of the Round it is scheduled for, and changes nothing before it.")]
    public void ShouldApplyATechnologyFromItsRoundAndNotBefore([Values] bool isPatchYieldBonus)
    {
        const int FROM_ROUND = 9;

        FoodSimulationValues values = BuildTrialValues();

        if (isPatchYieldBonus)
        {
            values = values with
            {
                YieldModifiersByTechnologyId = new Dictionary<int, IReadOnlyList<YieldModifier>>(),
                PatchYieldBonusesByTechnologyId = new Dictionary<int, IReadOnlyList<PatchYieldBonus>>
                {
                    [_TECHNOLOGY_ID] = [new PatchYieldBonus(_BERRIES_TYPE_ID, Biome: null, Geography: null, MaximumBonus: 500)]
                }
            };
        }

        FoodSimulationScenario scenario = BuildTrialScenario();

        FoodSimulationResult without = FoodSimulation.Run(scenario, values);
        FoodSimulationResult with = FoodSimulation.Run(scenario with { Technologies = [new FoodSimulationTechnology(_TECHNOLOGY_ID, FROM_ROUND)] }, values);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(with.Rounds.Take(FROM_ROUND - 1), Is.EqualTo(without.Rounds.Take(FROM_ROUND - 1)));
            Assert.That(with.Rounds[FROM_ROUND - 1].FoodProduced, Is.GreaterThan(without.Rounds[FROM_ROUND - 1].FoodProduced));
        }
    }

    [Test, Description("A patch that requires research gives nothing until the Round its technology arrives, then counts from that Round's harvest.")]
    public void ShouldWorkAGatedPatchOnlyFromItsTechnologysRound()
    {
        const int FROM_ROUND = 9;

        FoodSimulationValues values = BuildTrialValues();

        values = values with
        {
            MapResourceTypes = values.MapResourceTypes.ToDictionary(entry => entry.Key, entry => entry.Value with { RequiresResearchToExtract = true }),
            YieldModifiersByTechnologyId = new Dictionary<int, IReadOnlyList<YieldModifier>>(),
            ExtractableTypeIdsByTechnologyId = new Dictionary<int, IReadOnlyList<int>> { [_TECHNOLOGY_ID] = [_BERRIES_TYPE_ID] }
        };

        // Fed from its cargo, so the village is finished and harvesting by then without the patch.
        FoodSimulationScenario scenario = BuildTrialScenario() with { StartingForage = _AMPLE_FORAGE };

        FoodSimulationResult without = FoodSimulation.Run(scenario, values);
        FoodSimulationResult with = FoodSimulation.Run(scenario with { Technologies = [new FoodSimulationTechnology(_TECHNOLOGY_ID, FROM_ROUND)] }, values);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(with.Rounds.Take(FROM_ROUND - 1), Is.EqualTo(without.Rounds.Take(FROM_ROUND - 1)));
            Assert.That(with.Rounds[FROM_ROUND - 1].FoodProduced, Is.GreaterThan(without.Rounds[FROM_ROUND - 1].FoodProduced));
        }
    }

    [Test, Description("A technology that would change nothing, and a trial value the game could not hold, are refused rather than giving a misleading comparison.")]
    public void ShouldRefuseATechnologyOrTrialThatCannotBePlayed()
    {
        FoodSimulationValues values = BuildTrialValues();
        FoodSimulationScenario scenario = BuildTrialScenario();
        FoodSimulationTechnology technology = new(_TECHNOLOGY_ID, FromRound: 2);

        (FoodSimulationScenario Scenario, FoodSimulationTrial Trial)[] refused =
        [
            (scenario with { Technologies = [new FoodSimulationTechnology(999, FromRound: 2)] }, new FoodSimulationTrial()),
            (scenario with { Technologies = [technology, technology with { FromRound = 3 }] }, new FoodSimulationTrial()),
            (scenario, new FoodSimulationTrial { FoodPerNewPerson = 0 }),
            (scenario, new FoodSimulationTrial { StripRates = new Dictionary<ExtractionMethod, ScaledPercent> { [ExtractionMethod.Mine] = ScaledPercent.FromWholePercent(10) } }),
            (scenario, new FoodSimulationTrial { Biomes = new Dictionary<BiomeType, FoodSimulationBiomeTrial> { [BiomeType.Tundra] = new() } }),
            (scenario, new FoodSimulationTrial { Modifiers = new() { Yields = [new(2, new YieldModifier(TileResource.Hunt, BiomeType.Grassland, FlatValue: 0, PercentValue: 200))] } }),
            (scenario, new FoodSimulationTrial { Modifiers = new() { PatchYields = [new(2, new PatchYieldBonus(999, Biome: null, Geography: null, MaximumBonus: 100))] } }),
            (scenario, new FoodSimulationTrial { Modifiers = new() { PatchYields = [new(2, new PatchYieldBonus(_BERRIES_TYPE_ID, Biome: null, Geography: null, MaximumBonus: 0))] } })
        ];

        using (Assert.EnterMultipleScope())
        {
            foreach ((FoodSimulationScenario refusedScenario, FoodSimulationTrial trial) in refused)
            {
                Assert.That(() => FoodSimulation.Compare(refusedScenario, values, trial), Throws.ArgumentException);
            }
        }
    }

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
        FoodSimulationScenario scenario = BuildScenario() with { StartingForage = ScaledAmount.Zero, FoundOnRound = 21, Rounds = 20 };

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
            Rounds = 20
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
        FoodSimulationScenario misplacedPatch = BuildScenario() with { SurroundingTiles = [new FoodSimulationTile(BiomeType.Ocean) { Patches = [new FoodSimulationPatch(_BERRIES_TYPE_ID)] }] };
        FoodSimulationScenario noMovement = BuildScenario() with { MovementLeftWhenFounding = ScaledPercent.Zero };
        FoodSimulationScenario tooLong = BuildScenario() with { Rounds = FoodSimulation.MAX_ROUNDS + 1 };

        using (Assert.EnterMultipleScope())
        {
            foreach (FoodSimulationScenario scenario in new[] { onWater, unknownBiome, unknownPatch, misplacedPatch, noMovement, tooLong })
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

    /// <summary>
    /// A Settler that goes a little hungry on the way to a riverbank with berries, so it arrives with injured, and builds long enough for regrowth to matter, then a village on half rations that outlives its golden age.
    /// </summary>
    internal static FoodSimulationScenario BuildTrialScenario()
    {
        return BuildScenario() with
        {
            StartingForage = ScaledAmount.Zero,
            FoundOnRound = 3,
            MovesUntilFounding = true,
            CivilianRation = Ration.Half,
            Rounds = 25,
            FoundingTile = new FoodSimulationTile(BiomeType.Grassland)
            {
                Rivers = new TileRivers { North = RiverWidth.Medium, South = RiverWidth.Large },
                Patches = [new FoodSimulationPatch(_BERRIES_TYPE_ID) { Quantity = ScaledAmount.FromWhole(600) }]
            },
            SurroundingTiles = [.. Enumerable.Repeat(new FoodSimulationTile(BiomeType.Grassland), 3)]
        };
    }

    internal static FoodSimulationValues BuildTrialValues()
    {
        FoodSimulationValues values = BuildValues(grasslandForage: 90, villageBuildPoints: _TROOPS * 4);

        var diet = new FoodSimulationDiet(
            ScaledAmount.FromWhole(1),
            new[] { _FORAGE_ASSET_ID, _BERRIES_ASSET_ID, _FISH_ASSET_ID }.ToDictionary(assetId => assetId, _ => ScaledAmount.Scale));

        return values with
        {
            CivilianDiet = diet,
            Settler = values.Settler with { Diet = diet },
            SustenanceAssetIds = new Dictionary<SustenanceResource, int> { [SustenanceResource.Forage] = _FORAGE_ASSET_ID, [SustenanceResource.Fish] = _FISH_ASSET_ID },
            StorageClassIdByBankableAssetId = new Dictionary<int, int> { [_FORAGE_ASSET_ID] = 1, [_BERRIES_ASSET_ID] = 1, [_FISH_ASSET_ID] = 1 },
            YieldModifiersByTechnologyId = new Dictionary<int, IReadOnlyList<YieldModifier>>
            {
                [_TECHNOLOGY_ID] = [new YieldModifier(TileResource.Forage, BiomeType.Grassland, FlatValue: 0, PercentValue: 200)]
            }
        };
    }

    private static FoodSimulationTrial ChangeGrassland(FoodSimulationBiomeTrial change)
    {
        return new FoodSimulationTrial { Biomes = new Dictionary<BiomeType, FoodSimulationBiomeTrial> { [BiomeType.Grassland] = change } };
    }

    private static FoodSimulationTrial ChangeBerries(FoodSimulationMapResourceTrial change)
    {
        return new FoodSimulationTrial { MapResourceTypes = new Dictionary<int, FoodSimulationMapResourceTrial> { [_BERRIES_TYPE_ID] = change } };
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
                    new Dictionary<TileResource, ScaledAmount> { [TileResource.Forage] = ScaledAmount.FromWhole(grasslandForage), [TileResource.RiverFish] = ScaledAmount.FromWhole(15) }),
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
