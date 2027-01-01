using AscendantEmpire.Application;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Services;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndTurn;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Technologies;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Domain.Enums.UnitDesigns;
using AscendantEmpire.Tests.Features.Maps.MapResources;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.FoodSimulator;

/// <summary>
/// Plays the same scenario through the game's own pipeline steps and through <see cref="FoodSimulation"/>, and compares them Round by Round.
/// </summary>
/// <remarks>
/// <para>
/// This is what keeps the simulation honest. It shares the game's calculators but has its own copy of the order they run in, and nothing else would notice that copy
/// falling out of step.
/// </para>
/// <para>
/// The steps are built from the application's own registrations and run in the order they declare, and the simulation's figures come through
/// <see cref="FoodSimulationValuesReader"/>, so both sides read one catalogue. That catalogue is this fixture's own rather than the seed's, so rebalancing the game
/// cannot quietly stop a scenario covering what it is here to cover.
/// </para>
/// <para>
/// On SQL Server because the steps need raw SQL, transactions and <c>ExecuteDelete</c>. Surplus is not compared, since the game does not store it.
/// </para>
/// </remarks>
[TestFixture]
internal class FoodSimulationParityTests : GameSqlServerTestBase
{
    private const int _MAP_SIZE = 5;
    private const int _MAP_OFFSET = 101;
    private const int _VILLAGE_X = 2;
    private const int _VILLAGE_Y = 2;
    private const int _SETTLER_TROOPS = 100;
    private const long _MOVEMENT_POINTS_RAW = 1_000;
    private const string _BERRIES_ASSET_CODE = "Foodstuffs.PlantFoods.Berries";

    /// <summary>The most casualties of which none die on any roll, so the game and the simulation cannot disagree about deaths.</summary>
    private const int _MOST_CASUALTIES_WITHOUT_A_DEATH = 3;

    private static readonly Type[] _START_ROUND_STEPS = [typeof(HarvestSettlementTerritory)];

    private static readonly Type[] _END_ROUND_STEPS = [typeof(FeedSettlements), typeof(HealTroops), typeof(RegenerateMapResources), typeof(RegenerateTileSustenance)];

    private ServiceProvider _services = null!;
    private int _gameId;
    private int _playerId;
    private int _turnQueueId;
    private int _settlerTemplateId;
    private int _villageStructureId;
    private int _berriesTypeId;
    private int _timberTypeId;
    private int _technologyId;
    private IReadOnlyDictionary<SustenanceResource, int> _sustenanceAssetIds = null!;
    private FoodSimulationValues _values = null!;

    [SetUp]
    public async Task SetUpCatalogueAsync()
    {
        _services = new ServiceCollection()
            .AddLogging()
            .AddApplicationServices()
            .AddSingleton(DbFactory)
            .BuildServiceProvider();

        await SeedStarterAssetsAsync();
        await SeedStarterBuildingsAsync();
        await SeedCatalogueAsync();
        await SeedGameRowsAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        await using AsyncServiceScope scope = _services.CreateAsyncScope();

        ServiceResult<FoodSimulationValues> values = await scope.ServiceProvider.GetRequiredService<IFoodSimulationValuesReader>().GetValuesAsync(context);

        Assert.That(values.HasSucceeded, Is.True, () => string.Join("; ", values.Errors));

        _values = values.SuccessValue!;
    }

    [TearDown]
    public async Task DisposeServicesAsync()
    {
        await _services.DisposeAsync();
    }

    [Test, Description("A village that is always fed matches the game every Round: the finishing Round with no meal, its first and last golden age Rounds and those after, its patches, river, full storehouse and spare workers.")]
    public async Task ShouldMatchTheGameForAnAlwaysFedVillageAsync()
    {
        FoodSimulationScenario scenario = BuildScenario(rounds: 16) with { StartingTroops = 300, StartingForage = ScaledAmount.FromWhole(49_900) };

        FoodSimulationResult simulated = FoodSimulation.Run(scenario, _values);
        IReadOnlyList<FoodSimulationRound> played = await PlayAsync(scenario);

        Assert.That(simulated.VillageFinishedOnRound, Is.Not.Null, "The scenario has to finish its village to cover anything after it.");

        int finishedOnRound = simulated.VillageFinishedOnRound!.Value;

        using (Assert.EnterMultipleScope())
        {
            // What the scenario is here to cover, so a change that stops it doing so is not mistaken for agreement.
            Assert.That(RoundOf(simulated, finishedOnRound + 1).Joined, Is.GreaterThan(0));
            Assert.That(RoundOf(simulated, finishedOnRound + GoldenAge.LENGTH_IN_ROUNDS).Joined, Is.GreaterThan(0));
            Assert.That(RoundOf(simulated, finishedOnRound + GoldenAge.LENGTH_IN_ROUNDS + 1).Joined, Is.Zero);
            Assert.That(simulated.Rounds.Any(round => round.FoodWasted > ScaledAmount.Zero), Is.True);
            Assert.That(simulated.Rounds.Any(round => round.SpareWorkers > 0), Is.True);
            Assert.That(simulated.Rounds.Sum(round => round.Births), Is.GreaterThan(0));
            Assert.That(simulated.Rounds.Sum(round => round.Deaths), Is.Zero);
        }

        Assert.That(played, Is.EqualTo(simulated.Rounds.Select(ToComparable)));
    }

    [Test, Description("A Settler that goes hungry on the way, then eats well where it founds, matches the game every Round, covering a Force healing and the village it finishes healing the rest.")]
    public async Task ShouldMatchTheGameForASettlerThatGoesHungryThenHealsAsync()
    {
        FoodSimulationScenario scenario = BuildScenario(rounds: 12) with
        {
            FoundOnRound = 4,
            MovesUntilFounding = true,
            MovementLeftWhenFounding = ScaledPercent.FromWholePercent(50)
        };

        FoodSimulationResult simulated = FoodSimulation.Run(scenario, _values);
        IReadOnlyList<FoodSimulationRound> played = await PlayAsync(scenario);

        int finishedOnRound = simulated.VillageFinishedOnRound ?? int.MaxValue;
        FoodSimulationRound[] hungryRounds = [.. simulated.Rounds.Where(round => round.RoundNumber < scenario.FoundOnRound)];

        using (Assert.EnterMultipleScope())
        {
            // At this many casualties a Round nobody dies whatever is rolled, which is what lets a hungry Settler be compared at all.
            int injuredBefore = 0;

            foreach (FoodSimulationRound round in hungryRounds)
            {
                Assert.That(round.Injured - injuredBefore + round.Deaths, Is.InRange(1, _MOST_CASUALTIES_WITHOUT_A_DEATH));

                injuredBefore = round.Injured;
            }

            Assert.That(simulated.Rounds.Where(round => round.RoundNumber < finishedOnRound).Sum(round => round.Healed), Is.GreaterThan(0), "The Force has to heal.");
            Assert.That(simulated.Rounds.Where(round => round.RoundNumber > finishedOnRound).Sum(round => round.Healed), Is.GreaterThan(0), "The village has to heal.");
        }

        Assert.That(played, Is.EqualTo(simulated.Rounds.Select(ToComparable)));
    }

    [Test, Description("A Settler with next to nothing to eat matches the game on food eaten and total casualties; its deaths are not compared, because the game rolls them.")]
    public async Task ShouldMatchTheGameOnFoodAndCasualtiesForAStarvingSettlerAsync()
    {
        FoodSimulationScenario scenario = BuildScenario(rounds: 1) with { FoundingTile = new FoodSimulationTile(BiomeType.Desert), FoundOnRound = 2 };

        FoodSimulationRound simulated = FoodSimulation.Run(scenario, _values).Rounds.Single();
        FoodSimulationRound played = (await PlayAsync(scenario)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_SETTLER_TROOPS - simulated.Healthy, Is.GreaterThan(_MOST_CASUALTIES_WITHOUT_A_DEATH));
            Assert.That(played.FoodEaten, Is.EqualTo(simulated.FoodEaten));
            Assert.That(_SETTLER_TROOPS - played.Healthy, Is.EqualTo(_SETTLER_TROOPS - simulated.Healthy));
        }
    }

    [Test, Description("A technology and labour and take-rate modifiers that arrive part-way match the game, which first uses what it gains at the end of a Turn in the next Round's harvest.")]
    public async Task ShouldMatchTheGameWhenBonusesArrivePartWayAsync()
    {
        const int TECHNOLOGY_ROUND = 6;
        const int MODIFIER_ROUND = 7;

        // Few enough people that, once the labour modifier lifts Grassland above the Coastal tile, the Grassland takes them all.
        FoodSimulationScenario scenario = BuildScenario(rounds: 10) with { StartingTroops = 85, Technologies = [new FoodSimulationTechnology(_technologyId, TECHNOLOGY_ROUND)] };

        FoodSimulationValues values = _values with
        {
            Modifiers = new FoodSimulationModifierSchedule
            {
                Labour = [new(MODIFIER_ROUND, new LabourModifier(BiomeType.Grassland, FlatValue: 0, PercentValue: -200))],
                Extraction = [new(MODIFIER_ROUND, new ExtractionModifier(ExtractionMethod.Gather, FlatValue: 0, PercentValue: 500))]
            }
        };

        FoodSimulationResult simulated = FoodSimulation.Run(scenario, values);
        FoodSimulationResult withoutModifiers = FoodSimulation.Run(scenario, _values);
        FoodSimulationResult withoutTechnology = FoodSimulation.Run(scenario with { Technologies = [] }, _values);

        var autoTilesByRound = new List<int[]>();

        IReadOnlyList<FoodSimulationRound> played = await PlayAsync(scenario, afterTurnAsync: async roundNumber =>
        {
            autoTilesByRound.Add(await ReadAutoTilesAsync());

            if (roundNumber == TECHNOLOGY_ROUND - 1)
            {
                await DiscoverTechnologyAsync(roundNumber);
            }

            if (roundNumber == MODIFIER_ROUND - 1)
            {
                await GrantModifiersAsync();
            }
        });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(RoundOf(simulated, TECHNOLOGY_ROUND).FoodProduced, Is.GreaterThan(RoundOf(withoutTechnology, TECHNOLOGY_ROUND).FoodProduced));
            Assert.That(RoundOf(simulated, MODIFIER_ROUND).FoodProduced, Is.GreaterThan(RoundOf(withoutModifiers, MODIFIER_ROUND).FoodProduced));

            // Both reuse tiles and numbers under the unique indexes, which only a real database enforces.
            (int[] Before, int[] After)[] harvests = [.. autoTilesByRound.Zip(autoTilesByRound.Skip(1))];
            string picks = string.Join(" | ", autoTilesByRound.Select(tiles => string.Join(",", tiles)));

            Assert.That(harvests.Any(harvest => harvest.Before.Except(harvest.After).Any()), Is.True, $"No Auto tile was dropped: {picks}");
            Assert.That(harvests.Any(harvest => harvest.Before.Intersect(harvest.After).SequenceEqual(harvest.After.Intersect(harvest.Before)) == false), Is.True, $"No Auto tile changed places: {picks}");
        }

        Assert.That(played, Is.EqualTo(simulated.Rounds.Select(ToComparable)));
    }

    /// <summary>The tiles the game chose, in the order they are worked.</summary>
    private async Task<int[]> ReadAutoTilesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.SettlementExpansionTiles
            .Where(tile => tile.Selection == SettlementTileSelection.Auto)
            .OrderBy(tile => tile.ExpansionOrder)
            .Select(tile => tile.CampaignMapId)
            .ToArrayAsync();
    }

    /// <summary>
    /// Discovers the technology as <c>ApplyResearch</c> does, through the service that turns its grants into the Player's modifiers.
    /// </summary>
    private async Task DiscoverTechnologyAsync(int roundNumber)
    {
        await using AsyncServiceScope scope = _services.CreateAsyncScope();
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerTechnologies.Add(new PlayerTechnology
        {
            GameId = _gameId,
            PlayerId = _playerId,
            TechnologyId = _technologyId,
            Status = TechnologyStatus.Discovered,
            DirectedRequired = 1,
            DiscoveredOnRound = roundNumber,
            DiscoveryMethod = TechnologyDiscoveryMethod.DirectedResearch
        });

        await scope.ServiceProvider.GetRequiredService<IPlayerTechnologyYieldModifierService>().ReconcileAsync(context, _gameId, _playerId, CancellationToken.None);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Writes the labour and take-rate rows directly, since nothing in the game grants them yet.
    /// </summary>
    private async Task GrantModifiersAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerLabourModifiers.Add(new PlayerLabourModifier
        {
            GameId = _gameId,
            PlayerId = _playerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = _technologyId,
            BiomeTypeId = BiomeType.Grassland,
            PercentValue = -200
        });

        context.PlayerExtractionModifiers.Add(new PlayerExtractionModifier
        {
            GameId = _gameId,
            PlayerId = _playerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = _technologyId,
            ExtractionMethod = ExtractionMethod.Gather,
            PercentValue = 500
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// A Settler founding at once on a riverbank with berries, amid a mix of land and water with a second patch of berries and one of timber.
    /// </summary>
    private FoodSimulationScenario BuildScenario(int rounds)
    {
        return new FoodSimulationScenario
        {
            StartingTroops = _SETTLER_TROOPS,
            Rounds = rounds,
            FoundingTile = new FoodSimulationTile(BiomeType.Grassland)
            {
                Rivers = new TileRivers { South = RiverWidth.Medium },
                Patches = [new FoodSimulationPatch(_berriesTypeId) { Quantity = ScaledAmount.FromWhole(2_000) }]
            },
            SurroundingTiles =
            [
                new FoodSimulationTile(BiomeType.Grassland),
                new FoodSimulationTile(BiomeType.Forest)
                {
                    Patches = [new FoodSimulationPatch(_timberTypeId) { AmountByAssetId = new Dictionary<int, ScaledAmount> { [_values.MaterialAssetIds[MaterialResource.Wood]] = ScaledAmount.FromWhole(500) } }]
                },
                new FoodSimulationTile(BiomeType.Grassland) { Patches = [new FoodSimulationPatch(_berriesTypeId) { Quantity = ScaledAmount.FromWhole(700) }] },
                new FoodSimulationTile(BiomeType.Coastal),
                new FoodSimulationTile(BiomeType.Grassland),
                new FoodSimulationTile(BiomeType.Desert),
                new FoodSimulationTile(BiomeType.Grassland) { Rivers = new TileRivers { North = RiverWidth.Medium } },
                new FoodSimulationTile(BiomeType.Forest)
            ]
        };
    }

    private static FoodSimulationRound RoundOf(FoodSimulationResult result, int roundNumber)
    {
        return result.Rounds.Single(round => round.RoundNumber == roundNumber);
    }

    private static FoodSimulationRound ToComparable(FoodSimulationRound round)
    {
        return round with { Surplus = null };
    }

    /// <summary>
    /// Plays the scenario through the real steps and reads each Round back out of the database.
    /// </summary>
    /// <param name="afterTurnAsync">Run with the Round's number where <c>ApplyResearch</c> would be, after the Turn's other steps.</param>
    private async Task<IReadOnlyList<FoodSimulationRound>> PlayAsync(FoodSimulationScenario scenario, Func<int, Task>? afterTurnAsync = null)
    {
        int settlerId = await SeedWorldAsync(scenario);
        var rounds = new List<FoodSimulationRound>();

        for (int roundNumber = 1; roundNumber <= scenario.Rounds; roundNumber++)
        {
            Standing atStart = await ReadStandingAsync();

            await RunStepsAsync(TurnPipelineType.StartCampaignRound, _START_ROUND_STEPS, roundNumber, playerTurnId: null);

            int playerTurnId = await OpenTurnAsync(roundNumber);

            await PositionSettlerAsync(scenario, settlerId, roundNumber, playerTurnId);

            Standing beforeGathering = await ReadStandingAsync();

            await RunStepsAsync(TurnPipelineType.EndCampaignTurn, [typeof(Gathering)], roundNumber, playerTurnId);

            Standing afterGathering = await ReadStandingAsync();

            await RunStepsAsync(TurnPipelineType.EndCampaignTurn, [typeof(BuildingStructure)], roundNumber, playerTurnId);

            if (afterTurnAsync is not null)
            {
                await afterTurnAsync(roundNumber);
            }

            await CloseTurnAsync(playerTurnId);

            Standing beforeRoundEnd = await ReadStandingAsync();
            int healed = 0;
            ScaledAmount eatenByVillage = ScaledAmount.Zero;

            foreach (Type step in InPipelineOrder(_END_ROUND_STEPS))
            {
                Standing before = await ReadStandingAsync();

                await RunStepsAsync(TurnPipelineType.EndCampaignRound, [step], roundNumber, playerTurnId: null);

                Standing after = await ReadStandingAsync();

                if (step == typeof(HealTroops) || step == typeof(FeedSettlements))
                {
                    healed += before.Injured - after.Injured;
                }

                if (step == typeof(FeedSettlements))
                {
                    eatenByVillage = before.FoodHeld - after.FoodHeld;
                }
            }

            Standing atEnd = await ReadStandingAsync();
            (int births, int joined) = await ReadArrivalsAsync(roundNumber);
            (ScaledAmount produced, ScaledAmount wasted, int tilesWorked, long spareWorkers) = await ReadHarvestAsync(roundNumber);

            rounds.Add(new FoodSimulationRound
            {
                RoundNumber = roundNumber,
                Healthy = atEnd.Healthy,
                Injured = atEnd.Injured,
                Deaths = atStart.People + births + joined - atEnd.People,
                Births = births,
                Healed = healed,
                Joined = joined,
                FoodEaten = beforeGathering.FoodHeld - afterGathering.FoodHeld + (beforeGathering.FoodOnTheLand - afterGathering.FoodOnTheLand) + eatenByVillage,
                FoodProduced = produced,
                FoodWasted = wasted,
                FoodHeld = atEnd.FoodHeld,
                TilesWorked = tilesWorked,
                SpareWorkers = spareWorkers,
                BuildProgress = beforeRoundEnd.BuildProgress
            });
        }

        return rounds;
    }

    /// <summary>
    /// Runs steps built from the application's own registrations, each on a context of its own as the pipeline clears its tracker between them.
    /// </summary>
    private async Task RunStepsAsync(TurnPipelineType pipelineType, Type[] stepTypes, int roundNumber, int? playerTurnId)
    {
        foreach (Type stepType in InPipelineOrder(stepTypes))
        {
            await using AsyncServiceScope scope = _services.CreateAsyncScope();
            await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

            var step = (IPipelineProcess)ActivatorUtilities.CreateInstance(scope.ServiceProvider, stepType);

            TurnPipelineContextData data = playerTurnId is null
                ? new TurnPipelineContextData(pipelineType, _gameId, roundNumber) { SharedDbContext = context }
                : new TurnPipelineContextData(pipelineType, _gameId, _playerId, roundNumber) { SharedDbContext = context, PlayerTurnId = playerTurnId };

            string error = await step.ProcessAsync(data);

            Assert.That(error, Is.Empty, $"{stepType.Name} failed in Round {roundNumber}.");
        }
    }

    private Type[] InPipelineOrder(Type[] stepTypes)
    {
        using IServiceScope scope = _services.CreateScope();

        return [.. stepTypes.OrderBy(stepType => ((IPipelineProcess)ActivatorUtilities.CreateInstance(scope.ServiceProvider, stepType)).ExecutionOrder)];
    }

    /// <summary>
    /// Everything the comparison reads that a step can change, in rations where it is food.
    /// </summary>
    /// <param name="FoodOnTheLand">What is left on every tile and in every patch of berries, measured from an arbitrary zero, so only differences mean anything.</param>
    private sealed record Standing(int Healthy, int Injured, ScaledAmount FoodHeld, ScaledAmount FoodOnTheLand, ScaledAmount BuildProgress)
    {
        public int People => Healthy + Injured;
    }

    private async Task<Standing> ReadStandingAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var force = await context.UnitInstances.Select(unit => new { unit.HealthyCount, unit.InjuredCount }).SingleOrDefaultAsync();
        var segments = await context.PopulationSegments.Select(segment => new { segment.HealthyCount, segment.SickCount }).ToListAsync();
        Dictionary<int, long> balances = await context.AssetBankBalances.GroupBy(balance => balance.AssetId).ToDictionaryAsync(group => group.Key, group => group.Sum(balance => balance.Quantity));
        long takenRaw = await context.CampaignMapDepletions.SumAsync(depletion => depletion.ForageTaken + depletion.HuntTaken + depletion.FishTaken);
        long berriesRaw = await context.MapResourceInstances.Where(instance => instance.MapResourceTypeId == _berriesTypeId).SumAsync(instance => instance.Quantity ?? 0);
        long buildProgress = await context.StructureInstances.SumAsync(structure => structure.BuildPointsProgress);

        return new Standing(
            (force?.HealthyCount ?? 0) + segments.Sum(segment => segment.HealthyCount),
            (force?.InjuredCount ?? 0) + segments.Sum(segment => segment.SickCount),
            PriceInRations(balances),
            ScaledAmount.FromRaw(berriesRaw - takenRaw),
            ScaledAmount.FromRaw(buildProgress));
    }

    private async Task<(int Births, int Joined)> ReadArrivalsAsync(int roundNumber)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        SettlementPopulationChange? change = await context.SettlementPopulationChanges.SingleOrDefaultAsync(row => row.RoundNumber == roundNumber);

        return (change?.Births ?? 0, change?.Arrivals ?? 0);
    }

    private async Task<(ScaledAmount Produced, ScaledAmount Wasted, int TilesWorked, long SpareWorkers)> ReadHarvestAsync(int roundNumber)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        List<PlayerAssetProduction> production = await context.PlayerAssetProductions.Where(row => row.RoundNumber == roundNumber).ToListAsync();

        // Finishing the village writes its own tile as harvested before anything has been, so without a harvest the rows say nothing.
        int tilesWorked = production.Count == 0 ? 0 : await context.SettlementExpansionTiles.CountAsync(tile => tile.Status != SettlementExpansionStatus.Planned);

        long spareWorkers = await context.Settlements.Select(settlement => settlement.SpareWorkers).SingleOrDefaultAsync();

        return (
            PriceInRations(production.ToDictionary(row => row.AssetId, row => row.ProducedQuantity)),
            PriceInRations(production.ToDictionary(row => row.AssetId, row => row.LostQuantity)),
            tilesWorked,
            spareWorkers);
    }

    private ScaledAmount PriceInRations(Dictionary<int, long> amountsRaw)
    {
        IReadOnlyDictionary<int, long> costs = _values.CivilianDiet.RationCostByAssetId;

        return amountsRaw
            .Where(entry => costs.ContainsKey(entry.Key))
            .Aggregate(ScaledAmount.Zero, (sum, entry) => sum + new CarriedRation(entry.Key, entry.Value, costs[entry.Key]).InRations);
    }

    private async Task<int> OpenTurnAsync(int roundNumber)
    {
        await using AsyncServiceScope scope = _services.CreateAsyncScope();
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<int> turn = await scope.ServiceProvider.GetRequiredService<IPlayerTurnService>().OpenPlayerTurnAsync(context, _turnQueueId, _playerId, roundNumber);

        Assert.That(turn.HasSucceeded, Is.True, () => string.Join("; ", turn.Errors));

        return turn.SuccessValue;
    }

    private async Task CloseTurnAsync(int playerTurnId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await context.PlayerTurns.Where(turn => turn.Id == playerTurnId).ExecuteUpdateAsync(setters => setters.SetProperty(turn => turn.EndedAt, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Plays the Settler's own Turn: replenishes its movement, moves it, and founds the village when the scenario says to.
    /// </summary>
    private async Task PositionSettlerAsync(FoodSimulationScenario scenario, int settlerId, int roundNumber, int playerTurnId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        if (await context.UnitInstances.AnyAsync(unit => unit.Id == settlerId) == false)
        {
            return;
        }

        bool isFoundingRound = roundNumber == scenario.FoundOnRound;
        bool isTravelling = scenario.MovesUntilFounding && roundNumber < scenario.FoundOnRound;

        // The top row is outside the village's territory and has nothing on it, so each tile along it is one nobody has fed on.
        int tileId = isTravelling ? TileId(roundNumber - 1, 0) : TileId(_VILLAGE_X, _VILLAGE_Y);
        long movementLeft = isFoundingRound ? ScaledAmount.FromRaw(_MOVEMENT_POINTS_RAW).CalculateBonus(scenario.MovementLeftWhenFounding).RawValue : _MOVEMENT_POINTS_RAW;

        await context.UnitInstances
            .Where(unit => unit.Id == settlerId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(unit => unit.CampaignMapTileId, tileId).SetProperty(unit => unit.CampaignMovementRemaining, movementLeft));

        if (isFoundingRound == false)
        {
            return;
        }

        var structure = new StructureInstance
        {
            GameId = _gameId,
            CampaignMapTileId = tileId,
            StructureId = _villageStructureId,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = _playerId,
            CreatedOnTurnId = playerTurnId
        };

        context.Settlements.Add(new Settlement
        {
            GameId = _gameId,
            StructureInstance = structure,
            FoundingPlayerId = _playerId,
            Name = "Riverhold",
            Tier = SettlementTier.Village,
            FoundedOnRoundNumber = roundNumber,
            FoundedOnTurnId = playerTurnId
        });

        await context.SaveChangesAsync();

        await context.UnitInstances
            .Where(unit => unit.Id == settlerId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(unit => unit.BuildingStructureInstanceId, structure.Id));
    }

    private static int TileId(int x, int y)
    {
        return _MAP_OFFSET + (y * _MAP_SIZE) + x;
    }

    /// <summary>
    /// Lays the scenario out on the map, with the founding Biome everywhere outside the village's territory, and puts the Settler on it.
    /// </summary>
    private async Task<int> SeedWorldAsync(FoodSimulationScenario scenario)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Dictionary<(int X, int Y), FoodSimulationTile> territory = new() { [(_VILLAGE_X, _VILLAGE_Y)] = scenario.FoundingTile };

        (int X, int Y)[] surroundings =
        [
            .. Enumerable.Range(-1, 3)
                .SelectMany(_ => Enumerable.Range(-1, 3), (offsetY, offsetX) => (X: _VILLAGE_X + offsetX, Y: _VILLAGE_Y + offsetY))
                .Where(coord => coord != (_VILLAGE_X, _VILLAGE_Y))
        ];

        foreach (((int X, int Y) coord, FoodSimulationTile tile) in surroundings.Zip(scenario.SurroundingTiles))
        {
            territory[coord] = tile;
        }

        GameIndex game = await context.GameIndex.SingleAsync(row => row.Id == _gameId);
        Dictionary<BiomeType, CampaignBiome> biomes = await context.CampaignBiomes.ToDictionaryAsync(biome => biome.BiomeTypeId);
        CampaignGeography flat = await context.CampaignGeographies.SingleAsync(geography => geography.CampaignMapGeographyTypeId == CampaignMapGeographyType.Flat);

        for (int y = 0; y < _MAP_SIZE; y++)
        {
            for (int x = 0; x < _MAP_SIZE; x++)
            {
                FoodSimulationTile tile = territory.GetValueOrDefault((x, y)) ?? new FoodSimulationTile(scenario.FoundingTile.Biome);

                context.CampaignMaps.Add(new CampaignMap
                {
                    CampaignMapId = TileId(x, y),
                    GameId = _gameId,
                    XCoord = x,
                    YCoord = y,
                    BiomeTypeId = tile.Biome,
                    CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                    SouthRiver = tile.Rivers.South,
                    EastRiver = tile.Rivers.East,
                    Biome = biomes[tile.Biome],
                    Geography = flat,
                    Game = game,
                    FirstVisitor = null,
                    LastVisitor = null,
                    OwnedBy = null
                });
            }
        }

        await context.SaveChangesAsync();

        foreach (((int X, int Y) coord, FoodSimulationTile tile) in territory)
        {
            foreach (FoodSimulationPatch patch in tile.Patches)
            {
                await SeedPatchAsync(context, TileId(coord.X, coord.Y), patch);
            }
        }

        UnitInstance settler = TestUnits.WithCommand(new UnitInstance
        {
            GameId = _gameId,
            PlayerId = _playerId,
            PopulationAssetId = _civiliansAssetId,
            NationalityPlayerId = _playerId,
            CampaignMapTileId = TileId(_VILLAGE_X, _VILLAGE_Y),
            UnitTemplateId = _settlerTemplateId,
            InitialStrength = scenario.StartingTroops,
            HealthyCount = scenario.StartingTroops,
            CampaignMovementRemaining = _MOVEMENT_POINTS_RAW,
            CampaignMovementAtTurnStart = _MOVEMENT_POINTS_RAW
        });

        context.UnitInstances.Add(settler);
        await context.SaveChangesAsync();

        if (scenario.StartingForage > ScaledAmount.Zero)
        {
            context.AssetBanks.Add(new AssetBank
            {
                PlayerId = _playerId,
                Kind = AssetBankKind.Unit,
                UnitInstanceId = settler.Id,
                Balances = [new AssetBankBalance { AssetId = _sustenanceAssetIds[SustenanceResource.Forage], Quantity = scenario.StartingForage.RawValue }]
            });

            await context.SaveChangesAsync();
        }

        return settler.Id;
    }

    private async Task SeedPatchAsync(AscendantEmpireContext context, int tileId, FoodSimulationPatch patch)
    {
        bool isDistribution = patch.AmountByAssetId.Count > 0;

        var instance = new MapResourceInstance
        {
            GameId = _gameId,
            CampaignMapId = tileId,
            MapResourceTypeId = patch.MapResourceTypeId,
            Slot = MapResourceInstance.MIN_SLOT,
            Quantity = isDistribution ? null : patch.Quantity.RawValue,
            SpreadLimit = isDistribution ? null : 0,
            CreatedOnRound = 1
        };

        context.MapResourceInstances.Add(instance);
        await context.SaveChangesAsync();

        context.MapResourceInstanceAmounts.AddRange(patch.AmountByAssetId.Select(entry => new MapResourceInstanceAmount
        {
            MapResourceInstanceId = instance.Id,
            AssetId = entry.Key,
            GameId = _gameId,
            Amount = entry.Value.RawValue
        }));

        context.PlayerKnownMapResources.Add(new PlayerKnownMapResource { GameId = _gameId, PlayerId = _playerId, MapResourceInstanceId = instance.Id, DiscoveredOnRound = 1 });

        await context.SaveChangesAsync();
    }

    private async Task SeedCatalogueAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignBiomes.AddRange(
            BuildBiome(BiomeType.Grassland, labourRequirement: 30, forage: 40, hunt: 50, fodder: 20, wood: 10),
            BuildBiome(BiomeType.Forest, labourRequirement: 40, forage: 30, hunt: 30, wood: 60),
            BuildBiome(BiomeType.Coastal, labourRequirement: 20, fish: 80),
            BuildBiome(BiomeType.Desert, labourRequirement: 25, forage: 10));

        await context.SaveChangesAsync();
        await MapResourceTestSeed.EnsureGeographyAsync(context, CampaignMapGeographyType.Flat);

        _sustenanceAssetIds = await new SustenanceAssetReader().GetAssetIdsAsync(context);
        _civiliansAssetId = await PopulationAssetCodes.GetCiviliansAssetIdAsync(context);

        int berriesAssetId = await context.Assets.Where(asset => asset.Code == _BERRIES_ASSET_CODE).Select(asset => asset.Id).SingleAsync();

        int[] foodAssetIds =
        [
            _sustenanceAssetIds[SustenanceResource.Forage],
            _sustenanceAssetIds[SustenanceResource.Hunt],
            _sustenanceAssetIds[SustenanceResource.Fish],
            berriesAssetId
        ];

        var foodSet = new SupplySet
        {
            Code = SupplySetSeedData.HUMAN_FOOD,
            DisplayName = "Human Food",
            SupplyType = SupplyType.Food,
            Assets = [.. foodAssetIds.Select(assetId => new SupplySetAsset { AssetId = assetId, AmountPerUnit = SupplySetSeedData.DEFAULT_AMOUNT_PER_UNIT })]
        };

        var body = new UnitComponent
        {
            Code = UnitComponentSeedData.HUMAN_BODY_CODE,
            DisplayName = "Human",
            ComponentType = ComponentType.Body,
            Body = new UnitComponentBody { MovementDomain = DomainType.Land, CampaignMovementPoints = _MOVEMENT_POINTS_RAW, Power = 1_000, Hitpoints = 1_000 }
        };

        var village = new Structure
        {
            Code = StructureSeedData.VILLAGE_CODE,
            Name = "Village",
            RecordTypeId = (int)Domain.Enums.RecordType.Structure,
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = 250_000,
            SightRange = 2,
            SightDirection = DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = "village.png",
            FullImagePath = "village.png"
        };

        context.AddRange(foodSet, body, village);
        await context.SaveChangesAsync();

        context.UnitComponentSupplyRequirements.Add(new UnitComponentSupplyRequirement { UnitComponentId = body.Id, SupplySetId = foodSet.Id, Quantity = 1_000 });

        var template = new UnitTemplate { Code = GameSetupService.SETTLER_TEMPLATE_CODE, DisplayName = "Settler", MapImagePath = "settler.png", BodyComponentId = body.Id };

        context.UnitTemplates.Add(template);
        await context.SaveChangesAsync();

        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = template.Id,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = body.Id,
            MovementDomain = DomainType.Land,
            CampaignMovementPoints = _MOVEMENT_POINTS_RAW,
            Power = 1_000,
            Hitpoints = 1_000,
            FoodSupplySetId = foodSet.Id,
            FoodQuantity = 1_000
        });

        var technology = new Technology
        {
            Code = "TestForaging",
            DisplayName = "Test Foraging",
            IconPath = "test.png",
            Era = TechnologyEra.Stone,
            SortOrder = 1,
            DirectedRequired = 1,
            YieldModifierGrants =
            [
                new TechnologyYieldModifierGrant { Resource = TileResource.Forage, BiomeTypeId = BiomeType.Grassland, PercentValue = 200 },
                new TechnologyYieldModifierGrant { Resource = TileResource.Hunt, FlatValue = 5_000 }
            ]
        };

        context.Technologies.Add(technology);

        // Nothing spreads or reseeds, since the simulation leaves out what the game rolls for.
        var berries = new MapResourceType
        {
            Code = "TestBerries",
            DisplayName = "Test Berries",
            Category = new MapResourceCategory { Code = "TestFood", DisplayName = "Test Food", SortOrder = 1 },
            IsRenewable = true,
            ExtractionMethod = ExtractionMethod.Gather,
            IsFoundOnSight = true,
            DiscoveryLikelihood = 1m,
            EstimationFuzzyFactorMin = 0.1m,
            EstimationFuzzyFactorMax = 0.2m,
            SurvivalRounds = 100,
            ReseedLikelihood = 0m,
            Yields = [new MapResourceTypeYield { AssetId = berriesAssetId, AmountPerUnit = 1_000, IsEnabledByDefault = true }],
            Habitats = [new MapResourceHabitat { BiomeTypeId = BiomeType.Grassland, InitialQuantityMin = 1_000, InitialQuantityMax = 2_000, MaximumQuantity = 3_000_000, GrowthPercentage = 0.1m }]
        };

        context.MapResourceTypes.Add(berries);
        await context.SaveChangesAsync();

        _timberTypeId = await MapResourceTestSeed.SeedTimberAsync(context, BiomeType.Forest);
        _berriesTypeId = berries.Id;
        _technologyId = technology.Id;
        _settlerTemplateId = template.Id;
        _villageStructureId = village.Id;
    }

    private static CampaignBiome BuildBiome(BiomeType biomeType, int labourRequirement, int? forage = null, int? hunt = null, int? fish = null, int? fodder = null, int? wood = null)
    {
        return new CampaignBiome
        {
            BiomeTypeId = biomeType,
            Name = biomeType.ToString(),
            MovementCost = 1m,
            IsWater = biomeType == BiomeType.Coastal,
            IsTraversable = true,
            MapEditorHtmlColor = "#228b22",
            RegenerationPercent = 0.1m,
            LabourRequirement = labourRequirement,
            BaseForageValue = forage * ScaledAmount.Scale,
            BaseHuntValue = hunt * ScaledAmount.Scale,
            BaseFishValue = fish * ScaledAmount.Scale,
            BaseRiverFishValue = biomeType == BiomeType.Coastal ? null : 15 * ScaledAmount.Scale,
            BaseFodderValue = fodder * ScaledAmount.Scale,
            BaseWoodValue = wood * ScaledAmount.Scale
        };
    }

    private async Task SeedGameRowsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var game = new GameIndex
        {
            CampaignMapIndexId = 1,
            GameName = "Parity Game",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 20261230,
            BattleMapSize = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE,
            MapWidth = _MAP_SIZE,
            MapHeight = _MAP_SIZE,
            CampaignMapOffsetId = _MAP_OFFSET
        };

        context.GameIndex.Add(game);
        await context.SaveChangesAsync();

        var player = new Player
        {
            GameId = game.Id,
            RulerTitle = Player.DEFAULT_RULER_TITLE,
            RulerName = "Ruler",
            FactionName = "Faction",
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = Player.DEFAULT_RULER_PORTRAIT_PATH,
            Status = PlayerStatus.Active,
            CampaignOffsetId = 1
        };

        var turnQueue = new TurnQueue
        {
            GameId = game.Id,
            QueueType = TurnQueueType.Campaign,
            CurrentRoundNumber = 1,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        context.AddRange(player, turnQueue);
        await context.SaveChangesAsync();

        _gameId = game.Id;
        _playerId = player.Id;
        _turnQueueId = turnQueue.Id;
    }
}
