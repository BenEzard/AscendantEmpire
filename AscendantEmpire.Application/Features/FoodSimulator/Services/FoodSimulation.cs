using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.FoodSimulator;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.Application.Features.FoodSimulator.Services;

/// <summary>
/// Follows one Settler Round by Round from its first Turn to the village it founds, working out who eats, starves, heals and is born.
/// </summary>
/// <remarks>
/// <para>
/// Pure: the same scenario and values always give the same result. Every figure comes from the calculators the game itself uses, so the one thing written here is the
/// order they are called in, which has to match the turn pipeline. <c>FoodSimulationParityTests</c> runs the real steps beside it to catch the two drifting apart.
/// </para>
/// <para>
/// It departs from the game only where the game rolls, so that two runs can be compared: starvation kills the average share of its casualties, patches give the average
/// of their yield bonus, and they neither spread nor reseed. See <c>docs/design/food-simulator.md</c>.
/// </para>
/// </remarks>
internal static class FoodSimulation
{
    /// <summary>
    /// The most Rounds one run can last.
    /// </summary>
    internal const int MAX_ROUNDS = 50;

    /// <summary>
    /// Stands in for the Player, whose identity decides nothing here.
    /// </summary>
    private const int _PLAYER_ID = 1;

    /// <summary>
    /// The founding tile's id. The surrounding tiles count up from it.
    /// </summary>
    private const int _FOUNDING_TILE_ID = 1;

    private static readonly SustenanceResource[] _SUSTENANCE_RESOURCES = Enum.GetValues<SustenanceResource>();

    /// <summary>
    /// Runs a scenario twice, on the values given and on the same values with a trial's changes made to them.
    /// </summary>
    /// <remarks>
    /// The scenario's technologies count in both runs. The trial's hand-entered modifiers count only in its own.
    /// </remarks>
    /// <exception cref="ArgumentException">The scenario cannot be played, or the trial holds a change that cannot be made.</exception>
    public static FoodSimulationComparison Compare(FoodSimulationScenario scenario, FoodSimulationValues values, FoodSimulationTrial trial)
    {
        return new FoodSimulationComparison(Current: Run(scenario, values), Trial: Run(scenario, FoodSimulationTrialApplier.Apply(values, trial)));
    }

    /// <summary>
    /// Runs a scenario against a set of figures.
    /// </summary>
    /// <exception cref="ArgumentException">The scenario cannot be played, or names a Biome, MapResource or technology the values do not hold.</exception>
    public static FoodSimulationResult Run(FoodSimulationScenario scenario, FoodSimulationValues values)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(values);

        Validate(scenario, values);

        var state = new State(scenario, values);
        var rounds = new List<FoodSimulationRound>(scenario.Rounds);
        FoodSimulationOutcome? ending = null;

        for (int roundNumber = 1; roundNumber <= scenario.Rounds && ending is null; roundNumber++)
        {
            if (roundNumber == scenario.FoundOnRound && state.People < SettlementTierRules.For(SettlementTier.Village)!.MinimumTroops)
            {
                ending = FoodSimulationOutcome.TooFewToFound;

                break;
            }

            var round = new FoodSimulationRound { RoundNumber = roundNumber };

            ending = PlayRound(state, ref round);

            rounds.Add(round with
            {
                Healthy = state.Healthy,
                Injured = state.Injured,
                FoodHeld = PriceInRations(state.HeldRawByAssetId, state.IsVillageFinished ? values.CivilianDiet : values.Settler.Diet),
                BuildProgress = ScaledAmount.FromRaw(state.BuildPointsRaw)
            });
        }

        ending ??= state.IsVillageFinished ? FoodSimulationOutcome.VillageFinished : FoodSimulationOutcome.VillageNotFinished;

        return new FoodSimulationResult(ending.Value, state.VillageFinishedOnRound, rounds);
    }

    /// <summary>
    /// Plays one Round in the turn pipeline's order.
    /// </summary>
    /// <returns>How the run ended, or <see langword="null"/> where it carries on.</returns>
    private static FoodSimulationOutcome? PlayRound(State state, ref FoodSimulationRound round)
    {
        int roundNumber = round.RoundNumber;

        state.ApplyArrivals(roundNumber);

        if (state.IsVillageFinished)
        {
            HarvestTerritory(state, ref round);
        }
        else
        {
            if (state.Scenario.MovesUntilFounding && roundNumber <= state.Scenario.FoundOnRound)
            {
                state.Depletion = new CampaignMapDepletion();
            }

            bool wentShort = Gather(state, ref round);

            if (state.People == 0)
            {
                return FoodSimulationOutcome.Starved;
            }

            if (roundNumber >= state.Scenario.FoundOnRound && Build(state, roundNumber) == false)
            {
                return FoodSimulationOutcome.ConstructionAbandoned;
            }

            // A Settler that finished its village has moved in, and nobody in the village heals until its first meal.
            if (state.IsVillageFinished == false)
            {
                if (wentShort == false)
                {
                    round = round with { Healed = Heal(state, state.Values.Rules.WildHealingRate) };
                }

                RegenerateFoundingTile(state, roundNumber);
            }
        }

        RegeneratePatches(state);

        if (state.VillageFinishedOnRound < roundNumber)
        {
            FeedVillage(state, ref round);
        }

        return state.People == 0 ? FoodSimulationOutcome.Starved : null;
    }

    /// <summary>
    /// <c>HarvestSettlementTerritory</c>: places the village's workers, banks what they bring in, and strips the patches they worked.
    /// </summary>
    /// <remarks>
    /// Nobody chooses tiles here, and the game picks its own afresh every Round, so there is no expansion order to carry forward.
    /// </remarks>
    private static void HarvestTerritory(State state, ref FoodSimulationRound round)
    {
        FoodSimulationValues values = state.Values;

        Dictionary<int, SettlementTileHarvest> harvestByTileId = state.Tiles.ToDictionary(
            tile => tile.Id,
            tile => SettlementTileHarvestCalculator.MeasureFullYield(tile.Biome, tile.IsWater, tile.Rivers, ReadSettlementPatches(tile, state), state.HarvestValues));

        WorkAllocation allocation = SettlementTileHarvestCalculator.AllocateWorkers(
            RationedWorkforce.Calculate([(state.Healthy, state.Scenario.CivilianRation)], values.Rules.Rations),
            _FOUNDING_TILE_ID,
            state.Tiles.Select(tile => tile.Id).ToHashSet(),
            stored: [],
            harvestByTileId);

        round = round with { SpareWorkers = allocation.SpareWorkers, TilesWorked = allocation.Tiles.Count(tile => tile.Workers > 0) };

        SettlementHarvestTake harvest = SettlementTileHarvestCalculator.MeasureTake(
            allocation,
            harvestByTileId,
            state.HarvestValues.Rates,
            getBonusShare: _ => PatchYieldBonusRules.AVERAGE_SHARE);

        if (harvest.TakenByAssetId.Count == 0)
        {
            return;
        }

        Dictionary<int, long> producedRaw = harvest.TakenByAssetId.ToDictionary(entry => entry.Key, entry => entry.Value.RawValue);
        IReadOnlyDictionary<int, long> wastedRaw = Bank(state, producedRaw);

        foreach (SettlementPatchTake take in harvest.PatchTakes)
        {
            state.PatchesById[take.Patch.MapResourceInstanceId].Charge(take);
        }

        round = round with { FoodProduced = PriceInRations(producedRaw, values.CivilianDiet), FoodWasted = PriceInRations(wastedRaw, values.CivilianDiet) };
    }

    /// <summary>
    /// <c>Gathering</c>: the Settler eats off its tile, then from what it carries, and starves for whatever is still missing.
    /// </summary>
    /// <returns>Whether it went short, which stops it healing this Round.</returns>
    private static bool Gather(State state, ref FoodSimulationRound round)
    {
        FoodSimulationDiet diet = state.Values.Settler.Diet;
        ScaledAmount need = RationEffects.ScaleMeal(diet.RationsPerPerson * state.People, state.Scenario.ForceRation);

        if (need <= ScaledAmount.Zero)
        {
            return false;
        }

        SimulatedTile tile = state.FoundingTile;
        bool isTravelling = state.Scenario.MovesUntilFounding && round.RoundNumber < state.Scenario.FoundOnRound;
        IEnumerable<SimulatedPatch> patches = isTravelling ? [] : tile.Patches.Where(state.CanExtract);

        IReadOnlyCollection<FoodSource> sources = TileFoodSources.GetAvailable(
            tile.IsWater,
            state.HarvestValues.Yields,
            tile.Biome,
            state.Depletion,
            state.Values.SustenanceAssetIds,
            diet.RationCostByAssetId,
            [.. patches.SelectMany(patch => patch.ReadFoodStocks())],
            isTravelling ? null : tile.Rivers,
            state.Values.Rules.Rivers);

        FoodExtraction extraction = FoodExtractionCalculator.Extract(need, sources);

        foreach ((FoodSourceKey source, ScaledAmount taken) in extraction.Taken)
        {
            if (source.SourceType == FoodSourceType.Tile)
            {
                DepletionTaken.AddTaken(state.Depletion, source.Resource!.Value, taken);
            }
            else
            {
                state.PatchesById[source.MapResourceInstanceId!.Value].Eat(source.AssetId, taken);
            }
        }

        state.Depletion.FedOnRound = round.RoundNumber;

        ScaledAmount fedFromCargo = Eat(state, diet, extraction.Shortfall);
        ScaledAmount shortfall = extraction.Shortfall - fedFromCargo;

        round = round with { FoodEaten = extraction.NeedMet + fedFromCargo, Deaths = Starve(state, need, shortfall) };

        return shortfall > ScaledAmount.Zero;
    }

    /// <summary>
    /// <c>BuildingStructure</c>: a Turn's work on the village, moving the Settler into it when that finishes it.
    /// </summary>
    /// <returns><see langword="false"/> where the Settler is too weak to go on and gives up.</returns>
    private static bool Build(State state, int roundNumber)
    {
        ScaledAmount movementPoints = state.Values.Settler.CampaignMovementPoints;
        ScaledAmount movementLeft = roundNumber == state.Scenario.FoundOnRound ? movementPoints.CalculateBonus(state.Scenario.MovementLeftWhenFounding) : movementPoints;
        long buildPointsRequiredRaw = state.Values.VillageBuildPoints.RawValue;

        bool isTooSlow = ConstructionRateCalculator.IsTooSlowToFinishSettlement(
            buildPointsRemainingRaw: buildPointsRequiredRaw - state.BuildPointsRaw,
            bodyPowerRaw: state.Values.Settler.Power.RawValue,
            healthyCount: state.Healthy,
            campaignMovementRemainingRaw: movementLeft.RawValue,
            campaignMovementPointsRaw: movementPoints.RawValue);

        if (isTooSlow)
        {
            return false;
        }

        long workRaw = ConstructionRateCalculator.CalculateBuildPointsPerTurn(
            bodyPowerRaw: state.Values.Settler.Power.RawValue,
            healthyCount: state.Healthy,
            campaignMovementRemainingRaw: movementLeft.RawValue,
            campaignMovementPointsRaw: movementPoints.RawValue);

        state.BuildPointsRaw = Math.Min(buildPointsRequiredRaw, state.BuildPointsRaw + workRaw);

        if (state.BuildPointsRaw < buildPointsRequiredRaw)
        {
            return true;
        }

        Dictionary<int, long> cargo = new(state.HeldRawByAssetId);

        state.VillageFinishedOnRound = roundNumber;
        state.HeldRawByAssetId.Clear();
        Bank(state, cargo);

        return true;
    }

    /// <summary>
    /// <c>RegenerateTileSustenance</c>, for the tile the Settler fed on.
    /// </summary>
    /// <remarks>
    /// Only wild land needs it: a village's territory is managed land, which gives its full yield whatever was taken from it.
    /// </remarks>
    private static void RegenerateFoundingTile(State state, int roundNumber)
    {
        SimulatedTile tile = state.FoundingTile;
        FoodSimulationBiome biome = state.Values.Biomes[tile.Biome];

        if (biome.RegenerationPercent is not decimal regenerationPercent)
        {
            return;
        }

        ScaledAmount? riverFish = biome.BaseValues.TryGetValue(TileResource.RiverFish, out ScaledAmount riverValue) ? riverValue : null;

        foreach (SustenanceResource resource in _SUSTENANCE_RESOURCES)
        {
            ScaledAmount? biomeValue = biome.BaseValues.TryGetValue((TileResource)resource, out ScaledAmount value) ? value : null;

            if (RiverSustenanceBonus.Apply(biomeValue, riverFish, resource, tile.Rivers, tile.IsWater, state.Values.Rules.Rivers) is not ScaledAmount baseValue)
            {
                continue;
            }

            ScaledAmount taken = DepletionTaken.GetTaken(state.Depletion, resource);

            DepletionTaken.SetTaken(state.Depletion, resource, TileRegenerationCalculator.Regenerate(taken, baseValue, regenerationPercent, fedOn: state.Depletion.FedOnRound == roundNumber));
        }
    }

    /// <summary>
    /// <c>RegenerateMapResources</c>, without the spreading and reseeding that the game rolls for.
    /// </summary>
    private static void RegeneratePatches(State state)
    {
        foreach (SimulatedPatch patch in state.PatchesById.Values)
        {
            patch.Grow();
        }
    }

    /// <summary>
    /// <c>FeedSettlements</c>: the meal, then starvation if it fell short, or else growth, healing and newcomers.
    /// </summary>
    private static void FeedVillage(State state, ref FoodSimulationRound round)
    {
        Ration ration = state.Scenario.CivilianRation;
        ScaledAmount fullNeed = state.Values.CivilianDiet.RationsPerPerson * state.People;
        ScaledAmount need = RationEffects.ScaleMeal(fullNeed, ration);
        ScaledAmount fed = Eat(state, state.Values.CivilianDiet, need);
        ScaledAmount surplus = SettlementGrowthCalculator.CalculateSurplus(round.FoodProduced, need, fullNeed);

        round = round with { FoodEaten = fed, Surplus = surplus };

        if (fed < need)
        {
            round = round with { Deaths = Starve(state, need, need - fed) };

            return;
        }

        FoodSimulationRules rules = state.Values.Rules;
        bool isGoldenAge = state.Scenario.HasGoldenAge && GoldenAge.IsRunning(state.VillageFinishedOnRound!.Value, round.RoundNumber, rules.GoldenAgeLengthInRounds);
        int growthRatePerThousand = isGoldenAge ? rules.GoldenAgeGrowthRatePerThousand : rules.GrowthRatePerThousand;
        int newPeople = SettlementGrowthCalculator.CalculateNewPeople(surplus, state.Healthy, growthRatePerThousand, rules.FoodPerNewPerson);
        int births = SettlementGrowthCalculator.ApplyFertility([newPeople], [ration], rules.Rations)[0];

        state.Healthy += births;

        int healed = Heal(state, rules.VillageHealingRate);
        int joined = isGoldenAge ? rules.GoldenAgeNewcomersPerRound : 0;

        state.Healthy += joined;

        round = round with { Births = births, Healed = healed, Joined = joined };
    }

    /// <summary>
    /// Kills and injures for a meal that fell short.
    /// </summary>
    /// <returns>The dead, counted off the totals because a wound with nobody healthy left to take it kills instead.</returns>
    private static int Starve(State state, ScaledAmount need, ScaledAmount shortfall)
    {
        int peopleBefore = state.People;

        StarvationCasualties casualties = StarvationCasualtyCalculator.Calculate(
            peopleBefore,
            need,
            shortfall,
            StarvationCasualtyCalculator.AVERAGE_DEAD_SHARE_PER_THOUSAND,
            state.Values.Rules.StarvationSeverityPerThousand);

        (state.Healthy, state.Injured) = StarvationCasualtyCalculator.Apply(state.Healthy, state.Injured, casualties);

        return peopleBefore - state.People;
    }

    private static int Heal(State state, decimal rate)
    {
        int healed = NaturalHealing.CalculateHealed(state.Injured, rate);

        state.Injured -= healed;
        state.Healthy += healed;

        return healed;
    }

    /// <summary>
    /// Eats up to a need out of what is carried or banked.
    /// </summary>
    /// <returns>The rations that fed.</returns>
    private static ScaledAmount Eat(State state, FoodSimulationDiet diet, ScaledAmount need)
    {
        RationTake take = RationLeveller.Level([.. ReadCarriedRations(state.HeldRawByAssetId, diet)], need);

        foreach ((int assetId, long takenRaw) in take.TakeRawByAssetId)
        {
            state.HeldRawByAssetId[assetId] -= takenRaw;
        }

        return take.Fed;
    }

    /// <summary>
    /// Banks as much as the village has room for, in Asset order as the game credits it.
    /// </summary>
    /// <returns>What there was no room for, raw by Asset.</returns>
    private static IReadOnlyDictionary<int, long> Bank(State state, IReadOnlyDictionary<int, long> amountsRaw)
    {
        IReadOnlyDictionary<int, int> storageClassIds = state.Values.StorageClassIdByBankableAssetId;

        if (SettlementStorageRules.TryGetGenericPoolCapacity(SettlementTier.Village, out long poolCapacityRaw) == false)
        {
            throw new InvalidOperationException("A village has no authored storage pool.");
        }

        var capacity = new SettlementStorageCapacity(
            poolCapacityRaw,
            rawDedicatedCapacityByClassId: new Dictionary<int, long>(),
            rawHeldByClassId: state.HeldRawByAssetId.GroupBy(entry => storageClassIds[entry.Key]).ToDictionary(group => group.Key, group => group.Sum(entry => entry.Value)));

        var unplacedRaw = new Dictionary<int, long>();

        foreach ((int assetId, long amountRaw) in amountsRaw.Where(entry => entry.Value > 0).OrderBy(entry => entry.Key))
        {
            long placedRaw = capacity.Store(storageClassIds[assetId], amountRaw);

            state.HeldRawByAssetId[assetId] = state.HeldRawByAssetId.GetValueOrDefault(assetId) + placedRaw;
            unplacedRaw[assetId] = amountRaw - placedRaw;
        }

        return unplacedRaw;
    }

    private static ScaledAmount PriceInRations(IReadOnlyDictionary<int, long> amountsRaw, FoodSimulationDiet diet)
    {
        return ReadCarriedRations(amountsRaw, diet).Aggregate(ScaledAmount.Zero, (sum, ration) => sum + ration.InRations);
    }

    private static IEnumerable<CarriedRation> ReadCarriedRations(IReadOnlyDictionary<int, long> amountsRaw, FoodSimulationDiet diet)
    {
        return amountsRaw
            .Where(entry => diet.RationCostByAssetId.ContainsKey(entry.Key))
            .Select(entry => new CarriedRation(entry.Key, entry.Value, diet.RationCostByAssetId[entry.Key]));
    }

    /// <summary>
    /// A tile's patches as <c>SettlementPatchReader</c> hands them to the harvest, leaving out any a village would not work.
    /// </summary>
    private static List<SettlementPatch> ReadSettlementPatches(SimulatedTile tile, State state)
    {
        return
        [
            .. tile.Patches
                .Where(state.CanExtract)
                .Select(patch => patch.ToSettlementPatch(state.Values.StorageClassIdByBankableAssetId, state.PatchYieldBonuses))
                .OfType<SettlementPatch>()
        ];
    }

    private static void Validate(FoodSimulationScenario scenario, FoodSimulationValues values)
    {
        if (scenario.StartingTroops <= 0 || scenario.Rounds <= 0 || scenario.FoundOnRound <= 0 || scenario.StartingForage < ScaledAmount.Zero)
        {
            throw new ArgumentException("The starting troops, the Rounds and the founding Round must be above 0, and the starting Forage cannot be negative.");
        }

        if (scenario.Rounds > MAX_ROUNDS)
        {
            throw new ArgumentException($"A simulation can run for at most {MAX_ROUNDS} Rounds.");
        }

        if (scenario.MovementLeftWhenFounding.RawValue <= 0 || scenario.MovementLeftWhenFounding.RawValue > ScaledPercent.Scale)
        {
            throw new ArgumentException("A Settler needs some of its movement left to found a village, and cannot have more than all of it.");
        }

        FoodSimulationTile[] tiles = [scenario.FoundingTile, .. scenario.SurroundingTiles];

        if (tiles.FirstOrDefault(tile => values.Biomes.ContainsKey(tile.Biome) == false) is FoodSimulationTile unknownBiome)
        {
            throw new ArgumentException($"The values hold no Biome {unknownBiome.Biome}.");
        }

        foreach (FoodSimulationTile tile in tiles)
        {
            foreach (FoodSimulationPatch patch in tile.Patches)
            {
                if (values.MapResourceTypes.TryGetValue(patch.MapResourceTypeId, out FoodSimulationMapResourceType? type) == false)
                {
                    throw new ArgumentException($"The values hold no renewable MapResource type Id {patch.MapResourceTypeId}.");
                }

                if (FindHabitat(type, tile) is null)
                {
                    throw new ArgumentException($"{type.Code} cannot exist on a tile of {tile.Biome} and Geography {tile.Geography}.");
                }
            }
        }

        if (CampaignTileTerrain.IsWater(values.Biomes[scenario.FoundingTile.Biome].IsWater, values.WaterGeographies.Contains(scenario.FoundingTile.Geography)))
        {
            throw new ArgumentException("A village must be founded on land.");
        }

        // Refused rather than played, since a technology that changes nothing here would look like one that does not help.
        FoodSimulationTechnology? withoutEffect = scenario.Technologies.FirstOrDefault(technology => values.SchedulableTechnologyIds.Contains(technology.TechnologyId) == false);

        if (withoutEffect is not null)
        {
            throw new ArgumentException($"Technology Id {withoutEffect.TechnologyId} does not exist, or grants no yield bonus and opens no MapResource.");
        }

        if (scenario.Technologies.Any(technology => technology.FromRound <= 0) || scenario.Technologies.DistinctBy(technology => technology.TechnologyId).Count() < scenario.Technologies.Count)
        {
            throw new ArgumentException("Each technology must arrive once, in Round 1 or later.");
        }
    }

    private static RenewableHabitat? FindHabitat(FoodSimulationMapResourceType type, FoodSimulationTile tile)
    {
        return MapResourceRegenerationRules.FindHabitat(
            new Dictionary<int, Dictionary<HabitatScope, RenewableHabitat>>
            {
                [type.Id] = type.Habitats.ToDictionary(habitat => new HabitatScope(habitat.BiomeTypeId, habitat.CampaignMapGeographyTypeId))
            },
            type.Id,
            tile.Biome,
            tile.Geography);
    }

    /// <summary>
    /// The scenario as it stands part-way through a run.
    /// </summary>
    private sealed class State
    {
        public State(FoodSimulationScenario scenario, FoodSimulationValues values)
        {
            Scenario = scenario;
            Values = values;
            Healthy = scenario.StartingTroops;

            if (scenario.StartingForage > ScaledAmount.Zero)
            {
                HeldRawByAssetId[values.SustenanceAssetIds[SustenanceResource.Forage]] = scenario.StartingForage.RawValue;
            }

            int nextPatchId = 1;

            Tiles =
            [
                .. new[] { scenario.FoundingTile }.Concat(scenario.SurroundingTiles).Select((tile, index) => new SimulatedTile(
                    _FOUNDING_TILE_ID + index,
                    tile.Biome,
                    CampaignTileTerrain.IsWater(values.Biomes[tile.Biome].IsWater, values.WaterGeographies.Contains(tile.Geography)),
                    tile.Rivers,
                    [.. tile.Patches.Select(patch => new SimulatedPatch(nextPatchId++, patch, values.MapResourceTypes[patch.MapResourceTypeId], tile))]))
            ];

            PatchesById = Tiles.SelectMany(tile => tile.Patches).ToDictionary(patch => patch.Id);

            _yieldArrivals =
            [
                .. scenario.Technologies.SelectMany(
                    technology => values.YieldModifiersByTechnologyId.GetValueOrDefault(technology.TechnologyId, []),
                    (technology, modifier) => new FoodSimulationArrival<YieldModifier>(technology.FromRound, modifier)),
                .. values.Modifiers.Yields
            ];

            _patchYieldArrivals =
            [
                .. scenario.Technologies.SelectMany(
                    technology => values.PatchYieldBonusesByTechnologyId.GetValueOrDefault(technology.TechnologyId, []),
                    (technology, bonus) => new FoodSimulationArrival<PatchYieldBonus>(technology.FromRound, bonus)),
                .. values.Modifiers.PatchYields
            ];

            _extractableTypeArrivals =
            [
                .. scenario.Technologies.SelectMany(
                    technology => values.ExtractableTypeIdsByTechnologyId.GetValueOrDefault(technology.TechnologyId, []),
                    (technology, typeId) => new FoodSimulationArrival<int>(technology.FromRound, typeId))
            ];

            _arrivalRounds =
            [
                .. _yieldArrivals.Select(arrival => arrival.FromRound),
                .. _patchYieldArrivals.Select(arrival => arrival.FromRound),
                .. _extractableTypeArrivals.Select(arrival => arrival.FromRound),
                .. values.Modifiers.Labour.Select(arrival => arrival.FromRound),
                .. values.Modifiers.Extraction.Select(arrival => arrival.FromRound)
            ];

            HarvestValues = BuildHarvestValues(roundNumber: 1);
            PatchYieldBonuses = new PlayerPatchYieldBonuses(ReadArrived(_patchYieldArrivals, roundNumber: 1));
            _researchedTypeIds = [.. ReadArrived(_extractableTypeArrivals, roundNumber: 1)];
        }

        private readonly IReadOnlyList<FoodSimulationArrival<YieldModifier>> _yieldArrivals;
        private readonly IReadOnlyList<FoodSimulationArrival<PatchYieldBonus>> _patchYieldArrivals;
        private readonly IReadOnlyList<FoodSimulationArrival<int>> _extractableTypeArrivals;
        private readonly HashSet<int> _arrivalRounds;

        private HashSet<int> _researchedTypeIds;

        public FoodSimulationScenario Scenario { get; }
        public FoodSimulationValues Values { get; }

        /// <summary>The Player's yields, labour and strip rates, with everything that has arrived so far.</summary>
        public SettlementHarvestValues HarvestValues { get; private set; }

        /// <summary>The most each patch can give above its normal yield, with everything that has arrived so far.</summary>
        public PlayerPatchYieldBonuses PatchYieldBonuses { get; private set; }

        public int Healthy { get; set; }
        public int Injured { get; set; }
        public int People => Healthy + Injured;

        /// <summary>What the Settler carries, then what the village has banked.</summary>
        public Dictionary<int, long> HeldRawByAssetId { get; } = [];

        /// <summary>What has been taken from the tile the Settler stands on.</summary>
        public CampaignMapDepletion Depletion { get; set; } = new();

        public IReadOnlyList<SimulatedTile> Tiles { get; }
        public SimulatedTile FoundingTile => Tiles[0];
        public IReadOnlyDictionary<int, SimulatedPatch> PatchesById { get; }

        public long BuildPointsRaw { get; set; }
        public int? VillageFinishedOnRound { get; set; }
        public bool IsVillageFinished => VillageFinishedOnRound is not null;

        /// <summary>
        /// Brings in whatever arrives in this Round, before its harvest.
        /// </summary>
        public void ApplyArrivals(int roundNumber)
        {
            if (_arrivalRounds.Contains(roundNumber))
            {
                HarvestValues = BuildHarvestValues(roundNumber);
                PatchYieldBonuses = new PlayerPatchYieldBonuses(ReadArrived(_patchYieldArrivals, roundNumber));
                _researchedTypeIds = [.. ReadArrived(_extractableTypeArrivals, roundNumber)];
            }
        }

        /// <summary>
        /// Whether anyone can feed from or work a patch yet. One nobody can still regrows.
        /// </summary>
        public bool CanExtract(SimulatedPatch patch)
        {
            return patch.Type.RequiresResearchToExtract == false || _researchedTypeIds.Contains(patch.Type.Id);
        }

        private SettlementHarvestValues BuildHarvestValues(int roundNumber)
        {
            Dictionary<(BiomeType Biome, TileResource Resource), ScaledAmount?> baseYields = Values.Biomes
                .SelectMany(biome => biome.Value.BaseValues, (biome, baseValue) => (Biome: biome.Key, Resource: baseValue.Key, BaseValue: baseValue.Value))
                .ToDictionary(entry => (entry.Biome, entry.Resource), entry => (ScaledAmount?)entry.BaseValue);

            Dictionary<BiomeType, int> baseRequirements = Values.Biomes.ToDictionary(biome => biome.Key, biome => biome.Value.LabourRequirement);

            return new SettlementHarvestValues(
                PlayerYieldValues.FromModifiers(_PLAYER_ID, baseYields, ReadArrived(_yieldArrivals, roundNumber)),
                PlayerLabourRequirements.FromModifiers(_PLAYER_ID, baseRequirements, ReadArrived(Values.Modifiers.Labour, roundNumber)),
                PlayerExtractionRates.FromModifiers(_PLAYER_ID, Values.Rules.StripRates, ReadArrived(Values.Modifiers.Extraction, roundNumber)),
                Values.SustenanceAssetIds,
                Values.MaterialAssetIds,
                Values.CivilianDiet.RationCostByAssetId,
                Values.Rules.Rivers);
        }

        private static List<TModifier> ReadArrived<TModifier>(IReadOnlyList<FoodSimulationArrival<TModifier>> arrivals, int roundNumber)
        {
            return [.. arrivals.Where(arrival => arrival.FromRound <= roundNumber).Select(arrival => arrival.Modifier)];
        }
    }

    private sealed record SimulatedTile(int Id, BiomeType Biome, bool IsWater, TileRivers Rivers, IReadOnlyList<SimulatedPatch> Patches);

    /// <summary>
    /// One patch as it stands part-way through a run.
    /// </summary>
    private sealed class SimulatedPatch(int id, FoodSimulationPatch patch, FoodSimulationMapResourceType type, FoodSimulationTile tile)
    {
        /// <summary>Never null, since <see cref="Validate"/> refuses a patch that does not belong on its tile.</summary>
        private readonly RenewableHabitat _habitat = FindHabitat(type, tile)!;

        private long? _quantityRaw = type.IsDistribution ? null : patch.Quantity.RawValue;

        /// <summary>What it held when the village first worked it. Never cleared, since an exhausted patch stays empty here.</summary>
        private long? _firstWorkedQuantityRaw;

        private IReadOnlyCollection<DistributedQuantity> _amounts = type.IsDistribution
            ? [.. patch.AmountByAssetId.Select(entry => new DistributedQuantity { AssetId = entry.Key, Amount = entry.Value.RawValue })]
            : [];

        public int Id { get; } = id;

        public FoodSimulationMapResourceType Type => type;

        public IEnumerable<TileMapResourceStock> ReadFoodStocks()
        {
            return type.Yields.Select(yield => new TileMapResourceStock(
                Id,
                yield.AssetId,
                _quantityRaw is long quantityRaw ? PatchFoodQuantity.ToAssetAmount(quantityRaw, yield.AmountPerUnit) : null,
                yield.IsEnabledByDefault));
        }

        public void Eat(int assetId, ScaledAmount eaten)
        {
            long amountPerUnit = type.Yields.Single(yield => yield.AssetId == assetId).AmountPerUnit;

            if (eaten > ScaledAmount.Zero && amountPerUnit > 0)
            {
                _quantityRaw = PatchFoodQuantity.LowerBy(_quantityRaw!.Value, eaten, amountPerUnit);
            }
        }

        public SettlementPatch? ToSettlementPatch(IReadOnlyDictionary<int, int> storageClassIdByBankableAssetId, PlayerPatchYieldBonuses yieldBonuses)
        {
            if (ExtractionRateCalculator.BASE_STRIP_RATES.ContainsKey(type.ExtractionMethod) == false)
            {
                return null;
            }

            DistributedQuantity[] amounts = [.. _amounts.Where(amount => amount.Amount > 0 && storageClassIdByBankableAssetId.ContainsKey(amount.AssetId))];
            long quantityRaw = _quantityRaw ?? amounts.Sum(amount => amount.Amount);

            SettlementPatchYield[] yields = type.IsDistribution
                ? []
                : [
                    .. type.Yields
                        .Where(yield => yield.AmountPerUnit > 0 && yield.IsEnabledByDefault && storageClassIdByBankableAssetId.ContainsKey(yield.AssetId))
                        .OrderBy(yield => yield.AssetId)
                        .Select(yield => new SettlementPatchYield(yield.AssetId, yield.AmountPerUnit))
                ];

            if (quantityRaw <= 0 || (type.IsDistribution == false && yields.Length == 0))
            {
                return null;
            }

            // The slot only orders the patches on a tile, which their ids already do.
            return new SettlementPatch(
                Id,
                type.Id,
                Slot: 0,
                type.ExtractionMethod,
                type.IsDistribution,
                quantityRaw,
                amounts,
                yields,
                _firstWorkedQuantityRaw ?? quantityRaw,
                _habitat.GrowthPercentage)
            {
                MaximumYieldBonus = yieldBonuses.GetMaximumBonus(type.Id, tile.Biome, tile.Geography)
            };
        }

        public void Charge(SettlementPatchTake take)
        {
            _firstWorkedQuantityRaw ??= take.Patch.FirstWorkedQuantityRaw;

            if (_quantityRaw is long quantityRaw)
            {
                _quantityRaw = Math.Max(0, quantityRaw - take.ChargeRaw);

                return;
            }

            _amounts = [.. _amounts.Select(amount => amount with { Amount = Math.Max(0, amount.Amount - take.AssetsRawByAssetId.GetValueOrDefault(amount.AssetId)) })];
        }

        public void Grow()
        {
            var instance = new MapResourceRegenerationInstance { MapResourceInstanceId = Id, MapResourceTypeId = type.Id, Quantity = _quantityRaw, InstanceAmounts = _amounts };
            RegenerationCandidateType step = MapResourceRegenerationRules.Classify(instance, _habitat);

            if (step != RegenerationCandidateType.Grow)
            {
                return;
            }

            var candidate = new MapResourceRegenerationCandidate(instance, _habitat, step);

            MapResourceRegenerationRules.ApplyGrowth(candidate);

            _quantityRaw = candidate.Quantity;
            _amounts = candidate.InstanceAmounts;
        }
    }
}
