using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Authentication.Services;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.DatabaseSeeding.Executors;
using AscendantEmpire.Application.Features.DatabaseSeeding.Steps;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Domestic.Services;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Application.Features.FoodSimulator.Services;
using AscendantEmpire.Application.Features.Game.Executors;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Intelligence.Services;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Maps.MapGallery.Executors;
using AscendantEmpire.Application.Features.Maps.MapGallery.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Features.UnitComponents.Executors;
using AscendantEmpire.Application.Features.ForceOrders.Activities;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Application.Features.ForceOrders.Movement.Strategies;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions.Checks;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndTurn;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartTurn;
using AscendantEmpire.Application.Features.Units.Services;

using AscendantEmpire.Application.Common.Behaviours;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;

using AscendantEmpire.Domain.Entities.Identity;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace AscendantEmpire.Application;

public static class ApplicationStartup
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Every validator in this assembly is discovered, so a new one needs no line here.
        services.AddValidatorsFromAssembly(typeof(ApplicationStartup).Assembly);

        // Registered first, which makes it the outermost behaviour, so it covers validation as well as the handler.
        services.AddTransient(typeof(IPipelineBehaviour<,>), typeof(ExceptionHandlingBehaviour<,>));
        services.AddTransient(typeof(IPipelineBehaviour<,>), typeof(ValidationBehaviour<,>));

        // Stateless, so a singleton.
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

        services.AddScoped<IRefreshSessionService, RefreshSessionService>();

        // Its own hosted service rather than a job on the background pipeline below, because that pipeline runs user-initiated work and has no clock.
        services.AddHostedService<RefreshSessionPruningService>();

        services.AddScoped<ICampaignTurnService, CampaignTurnService>();
        services.AddScoped<ICampaignRoundService, CampaignRoundService>();
        services.AddScoped<IBattleRoundService, BattleRoundService>();
        services.AddScoped<ICampaignTurnAccessService, CampaignTurnAccessService>();
        services.AddScoped<IOwnCampaignTurnService, OwnCampaignTurnService>();
        services.AddScoped<IPlayerTurnService, PlayerTurnService>();

        // Lifecycle writers: the single writer for each of a Force's, a Structure's and a Battle's existence and position.
        services.AddScoped<IForceLifecycleWriter, ForceLifecycleWriter>();
        services.AddScoped<IStructureLifecycleWriter, StructureLifecycleWriter>();
        services.AddScoped<IBattleLifecycleWriter, BattleLifecycleWriter>();
        services.AddScoped<IBattleMovementWriter, BattleMovementWriter>();
        services.AddScoped<IBattleEngagementService, BattleEngagementService>();
        services.AddScoped<IBattleEntryDirectionReader, BattleEntryDirectionReader>();
        services.AddScoped<IPlayerBattleMapService, PlayerBattleMapService>();
        services.AddScoped<IBattleMapTreeReader, BattleMapTreeReader>();
        services.AddScoped<IBattleMapTerrainReader, BattleMapTerrainReader>();
        services.AddScoped<IBattleWitnessReader, BattleWitnessReader>();

        // Campaign map vision, rivers, ownership and territory.
        services.AddScoped<ISightDataReader, SightDataReader>();
        services.AddScoped<IFieldOfViewService, FieldOfViewService>();
        services.AddScoped<IWitnessService, WitnessService>();
        services.AddScoped<ISpottedForceReader, SpottedForceReader>();
        services.AddScoped<ISpottingService, SpottingService>();
        services.AddScoped<ICampaignRiverReader, CampaignRiverReader>();
        services.AddScoped<ICampaignOwnershipReader, CampaignOwnershipReader>();
        services.AddScoped<ICampaignTerritoryReader, CampaignTerritoryReader>();
        services.AddScoped<ITileTerritoryService, TileTerritoryService>();

        // Tile sustenance: what a tile yields, whether it can feed what stands on it, and what it regrows.
        services.AddScoped<IPlayerYieldValueReader, PlayerYieldValueReader>();
        services.AddScoped<IPlayerLabourRequirementReader, PlayerLabourRequirementReader>();
        services.AddScoped<IPlayerRationReader, PlayerRationReader>();
        services.AddScoped<IPlayerExtractionRateReader, PlayerExtractionRateReader>();
        services.AddScoped<IPlayerPatchYieldBonusReader, PlayerPatchYieldBonusReader>();
        services.AddScoped<IUnderfedForceResolver, StarvationUnderfedForceResolver>();
        services.AddScoped<ITileSupportEvaluator, TileSupportEvaluator>();
        services.AddScoped<IBiomeRegenerationValueReader, BiomeRegenerationValueReader>();
        services.AddScoped<ISustenanceAssetReader, SustenanceAssetReader>();
        services.AddScoped<IMaterialAssetReader, MaterialAssetReader>();
        services.AddScoped<ISupplySetMembershipReader, SupplySetMembershipReader>();
        services.AddScoped<ITileFoodStockReader, TileFoodStockReader>();
        services.AddScoped<ITileFoodDisclosureReader, TileFoodDisclosureReader>();
        services.AddScoped<IFoodConsumptionService, FoodConsumptionService>();

        services.AddScoped<ICoalitionResolver, SoloCoalitionResolver>();

        // Who has met whom.
        services.AddScoped<IPlayerRelationshipReader, PlayerRelationshipReader>();
        services.AddScoped<IFirstContactService, FirstContactService>();
        services.AddScoped<IContactReachReader, ContactReachReader>();
        services.AddScoped<IEncounterAnswerWriter, EncounterAnswerWriter>();

        // Sighting folds, run in this order by the RaiseSightingReports end-of-Turn process.
        services.AddScoped<IForceSightingFoldService, ForceSightingFoldService>();
        services.AddScoped<IStructureSightingFoldService, StructureSightingFoldService>();
        services.AddScoped<ICombatSightingFoldService, CombatSightingFoldService>();

        services.AddScoped<ICampaignMapGalleryService, CampaignMapGalleryService>();
        services.AddScoped<IGameSetupService, GameSetupService>();
        services.AddScoped<IGameContextService, GameContextService>();

        // Scoped so it shares the calling handler's context, which is what lets its placement writes join that handler's transaction.
        services.AddScoped<IBiomeImpliedMapResourceService, BiomeImpliedMapResourceService>();

        // Takes the context factory rather than a context: it is called from game setup, which owns its own context and bulk-copies on its own connection.
        services.AddScoped<IMapResourceInstantiationService, MapResourceInstantiationService>();
        services.AddScoped<IPlayerMapResourceDiscoveryService, PlayerMapResourceDiscoveryService>();
        services.AddScoped<IMapResourceRegenerationReader, MapResourceRegenerationReader>();
        services.AddScoped<IMapResourceRegenerationWriter, MapResourceRegenerationWriter>();
        services.AddScoped<ITakeableMapResourceReader, TakeableMapResourceReader>();
        services.AddScoped<ITileAssetReader, TileAssetReader>();
        services.AddScoped<ITileAssetDropService, TileAssetDropService>();

        // Asset banks.
        services.AddScoped<IAssetBankReader, AssetBankReader>();
        services.AddScoped<IAssetBankDrawdownService, AssetBankDrawdownService>();
        services.AddScoped<IAssetBankProvisioningService, AssetBankProvisioningService>();
        services.AddScoped<IAssetNetworkConnectivityService, AssetNetworkConnectivityService>();
        services.AddScoped<IAssetBankConquestService, AssetBankConquestService>();
        services.AddScoped<IAssetBankCapacityService, AssetBankCapacityService>();
        services.AddScoped<IAssetBankCreditService, AssetBankCreditService>();
        services.AddScoped<IAssetBankDeliveryService, AssetBankDeliveryService>();
        services.AddScoped<IAssetBankCargoService, AssetBankCargoService>();
        services.AddScoped<ICargoDivisionService, CargoDivisionService>();
        services.AddScoped<IAssetRoundRecorder, AssetRoundRecorder>();
        services.AddScoped<IForceCarryingCapacityReader, ForceCarryingCapacityReader>();
        services.AddScoped<IForceCargoReader, ForceCargoReader>();

        // No technology grants Carrying Capacity until T-19 authors one, so this answers with no modifiers - but the take paths hold the interface already.
        services.AddScoped<IPlayerCarryingCapacityReader, PlayerCarryingCapacityReader>();
        services.AddScoped<ICarriedFoodConsumptionService, CarriedFoodConsumptionService>();
        services.AddScoped<IPlayerAssetQuantityReader, PlayerAssetQuantityReader>();

        services.AddScoped<ICampParentResolver, CampParentResolver>();
        services.AddScoped<ISettlementCompletionService, SettlementCompletionService>();
        services.AddScoped<ISettlementPatchReader, SettlementPatchReader>();
        services.AddScoped<ISettlementRecruitmentService, SettlementRecruitmentService>();

        services.AddScoped<IFoodSimulationValuesReader, FoodSimulationValuesReader>();

        // Force context action pipeline. Display order comes from ForceActionType's value, so registration order here does not matter.
        services.AddScoped<IForceContextActionService, ForceContextActionService>();
        services.AddScoped<IForceActionContextBuilder, ForceActionContextBuilder>();
        services.AddScoped<IForceActionStrategy, SplitForceStrategy>();
        services.AddScoped<IForceActionStrategy, CreateVillageStrategy>();
        services.AddScoped<IForceActionStrategy, EstablishCampStrategy>();
        services.AddScoped<IForceActionStrategy, BattleStrategy>();
        services.AddScoped<IForceActionStrategy, InitiateBattleStrategy>();
        services.AddScoped<IForceActionStrategy, MakeContactStrategy>();
        services.AddScoped<IForceActionStrategy, TakeResourcesStrategy>();
        services.AddScoped<IForceActionStrategy, CancelActivityStrategy>();

        // What a Force can be engaged in across Turns. Registering one is enough for the Cancel Activity button to cover it.
        services.AddScoped<IForceActivity, SettlementConstructionActivity>();

        // Movement domain rules. Every DomainType needs an entry here - a domain with no strategy has no rule to be judged against, and its every move is refused.
        services.AddScoped<IMovementDomainStrategy, LandMovementStrategy>();
        services.AddScoped<IMovementDomainStrategy, WaterMovementStrategy>();
        services.AddScoped<IMovementDomainStrategy, BelowWaterMovementStrategy>();
        services.AddScoped<IMovementDomainStrategy, AirMovementStrategy>();
        services.AddScoped<IMovementDomainStrategy, NearEarthOrbitMovementStrategy>();

        // Possible action pipeline.
        services.AddScoped<IEndCampaignTurnPossibleActionService, EndCampaignTurnPossibleActionService>();
        services.AddScoped<IForcePerilReader, ForcePerilReader>();
        services.AddScoped<IForcesWithOrdersReader, ForcesWithOrdersReader>();
        services.AddScoped<IPossibleActionCheck, ForcesInPerilCheck>();
        services.AddScoped<IPossibleActionCheck, CampaignRemainingMovementCheck>();
        services.AddScoped<IPossibleActionCheck, BattleRemainingMovementCheck>();
        services.AddScoped<IPossibleActionCheck, ResearchSelectionCheck>();
        services.AddScoped<IPossibleActionCheck, TradeExpiryCheck>();

        // Turn pipelines. One open generic covers every pipeline, so a new pipeline needs no registration of its own - only its processes. A process left
        // unregistered fails silently, because the IEnumerable simply resolves without it. Registration order does not matter: each pipeline runs in
        // ExecutionOrder, which every process reads from EndCampaignTurnProcessOrder or one of its siblings.
        services.AddScoped(typeof(ITurnServicePipeline<>), typeof(TurnServicePipeline<>));

        // End of a Campaign Turn — runs for the Player whose turn is ending.
        services.AddScoped<IEndCampaignTurnProcess, Gathering>();
        services.AddScoped<IEndCampaignTurnProcess, BuildingStructure>();
        services.AddScoped<IEndCampaignTurnProcess, DeliverCampProduction>();
        services.AddScoped<IEndCampaignTurnProcess, Fortifying>();
        services.AddScoped<IEndCampaignTurnProcess, EvaluateForceOnHostileTerrain>();
        services.AddScoped<IEndCampaignTurnProcess, ApplyResearch>();
        services.AddScoped<IEndCampaignTurnProcess, RaiseSightingReports>();

        // End of a Campaign Round — runs once, after the last Player's turn in the Round.
        services.AddScoped<IEndCampaignRoundProcess, HealTroops>();
        services.AddScoped<IEndCampaignRoundProcess, RegenerateTileSustenance>();
        services.AddScoped<IEndCampaignRoundProcess, RegenerateMapResources>();
        services.AddScoped<IEndCampaignRoundProcess, ResolveTileTerritory>();
        services.AddScoped<IEndCampaignRoundProcess, FeedSettlements>();
        services.AddScoped<IEndCampaignRoundProcess, RecordAssetTotals>();
        services.AddScoped<IEndCampaignRoundProcess, EvaluateVictoryConditions>();

        // Start of a Campaign Round — runs once, before the first Player's turn.
        services.AddScoped<IStartCampaignRoundProcess, ReconcileSpottedForces>();
        services.AddScoped<IStartCampaignRoundProcess, HarvestSettlementTerritory>();

        // Start of a Campaign Turn — runs for the Player whose turn is beginning.
        services.AddScoped<IStartCampaignTurnProcess, AlertSentries>();
        services.AddScoped<IStartCampaignTurnProcess, CheckUnitSupply>();
        services.AddScoped<IStartCampaignTurnProcess, ReplenishMovementPoints>();
        services.AddScoped<IStartCampaignTurnProcess, GenerateResearchPoints>();

        // Start of a Battle Round — runs once per Battle, before the first Player's battle turn.
        services.AddScoped<IStartBattleRoundProcess, ReplenishBattleMovement>();

        // Generic background processing pipeline. The channel is a singleton so the handlers that enqueue jobs and the dispatcher that drains them share one
        // instance; each job's executor is resolved per-job from a fresh scope.
        services.AddSingleton<IBackgroundProcessingChannel, BackgroundProcessingChannel>();
        services.AddHostedService<BackgroundProcessingService>();
        services.AddScoped<IProcessExecutor, MapExportExecutor>();
        services.AddScoped<IProcessExecutor, MapImportExecutor>();
        services.AddScoped<IProcessExecutor, GenerateCampaignMapExecutor>();
        services.AddScoped<IProcessExecutor, RenderCampaignMapPreviewExecutor>();
        services.AddScoped<IProcessExecutor, CatalogueExportExecutor>();
        services.AddScoped<IProcessExecutor, CatalogueImportExecutor>();
        services.AddScoped<IProcessExecutor, DatabaseSeedExecutor>();
        services.AddScoped<IProcessExecutor, GameDeleteExecutor>();
        services.AddScoped<IProcessExecutor, GalleryMapDeleteExecutor>();

        // Each selectable part of the database seed is one ISeedStep, and the seed executor and the GET /system/seed/targets catalogue enumerate this same
        // collection, so the dialog's dependency graph and the order the seed runs in cannot drift apart. Registration order is not the run order -
        // SeedTargetResolver sorts by group and sort order, then by dependency.
        services.AddScoped<ISeedStep, GeographySeedStep>();
        services.AddScoped<ISeedStep, BiomeSeedStep>();
        services.AddScoped<ISeedStep, MapResourceCategorySeedStep>();
        services.AddScoped<ISeedStep, TagTypeSeedStep>();
        services.AddScoped<ISeedStep, TagSeedStep>();
        services.AddScoped<ISeedStep, UnitComponentSeedStep>();
        services.AddScoped<ISeedStep, StarterTemplateSeedStep>();
        services.AddScoped<ISeedStep, StorageClassSeedStep>();
        services.AddScoped<ISeedStep, AssetSeedStep>();
        services.AddScoped<ISeedStep, SupplySetSeedStep>();
        services.AddScoped<ISeedStep, ExperienceTypeSeedStep>();
        services.AddScoped<ISeedStep, TechnologySeedStep>();
        services.AddScoped<ISeedStep, MapResourceTypeSeedStep>();
        services.AddScoped<ISeedStep, StructureSeedStep>();
        services.AddScoped<ISeedStep, BuildingSeedStep>();

        // One technology requirement generator per customisation mode, so the selector finds something for every member of the enum and an unimplemented mode
        // refuses by name rather than failing as "nothing registered". Implementing a mode means swapping its registration for a real generator.
        services.AddScoped<ITechnologyRequirementGenerator, IdenticalTechnologyRequirementGenerator>();
        services.AddScoped<ITechnologyRequirementGenerator>(
            _ => new UnimplementedTechnologyRequirementGenerator(TechnologyCustomisation.RandomisedEqual));
        services.AddScoped<ITechnologyRequirementGenerator>(
            _ => new UnimplementedTechnologyRequirementGenerator(TechnologyCustomisation.FullyRandomised));

        services.AddScoped<IPlayerTechnologyAvailabilityService, PlayerTechnologyAvailabilityService>();
        services.AddScoped<IPlayerTechnologyYieldModifierService, PlayerTechnologyYieldModifierService>();
        services.AddScoped<IPlayerOfficerRankUnlockService, PlayerOfficerRankUnlockService>();
        services.AddScoped<IPlayerUnitUnlockService, PlayerUnitUnlockService>();
        services.AddScoped<IPlayerAssetUnlockService, PlayerAssetUnlockService>();
        services.AddScoped<IPlayerMapResourceResearchService, PlayerMapResourceResearchService>();
        services.AddScoped<IExperienceAllocator, ExperienceAllocator>();
        services.AddScoped<IExperienceAccrualReader, ExperienceAccrualReader>();

        return services;
    }
}
