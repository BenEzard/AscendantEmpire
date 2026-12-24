using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Classes;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Application.Features.Structures.Classes;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndTurn;

/// <summary>
/// Advances construction on every Structure the Player owns that is still being built, finishing the ones that reach 100%.
/// </summary>
/// <remarks>
/// <para>
/// Each Structure gains a Turn of its builder's work until its kind's <c>BuildPointsRequired</c> is met. The rate is recalculated from the builder every Turn and stored
/// as <c>BuildPointsPerTurn</c>, so a builder that loses people builds slower, and the same kind takes longer for a smaller Force. A Structure with no Force building it
/// (see <c>UnitInstance.BuildingStructureInstanceId</c>) makes no progress: it is discontinued.
/// </para>
/// <para>
/// On completing a Settlement the builder is removed from the map, and <see cref="ISettlementCompletionService"/> gives the Settlement its asset bank, its place in the
/// owner's networks, the builder's people as a population segment in that bank, and whatever the builder was carrying. Any other Structure only releases its builder,
/// which stays on the map as the Force it was.
/// </para>
/// <para>
/// A Settlement's builder that would need more than ten Turns to finish what is left - starved or wounded down to too few hands - abandons the work instead: it is absorbed with
/// whatever it carries, the owner is notified, and the Structure is left discontinued at the progress it reached.
/// </para>
/// <para>
/// A village is 2,800 points, and 200 healthy humans on a full Turn make 1,400 of them: founded during Turn 4 it is at 50% at the end of Turn 4, reaches 100% at the end of
/// Turn 5, and is complete during Turn 6. Half that Force takes twice as long. See <c>ConstructionRateCalculator</c> for the rate.
/// </para>
/// <para>
/// <b>The owner's Turns, not Rounds.</b> This runs at the end of one Player's Turn and only touches that Player's Structures, so a Structure advances once per Turn its
/// owner takes - and a Player who has not had a Turn builds nothing.
/// </para>
/// <para>
/// Every advance goes through <see cref="IStructureLifecycleWriter.ProgressAsync"/>, which writes the <c>Progressed</c> or <c>Completed</c> row alongside the change. That
/// is what puts construction into the intelligence feed: a watching Player's known-structure marker follows the progress, and the completion is reported to them. See
/// <c>docs/design/intelligence-and-sightings.md</c>.
/// </para>
/// <para>
/// On completion the Structure asserts over the ground, as its catalogue entry says it does: a claim, or ownership. A Structure that is a Settlement's asserts over the
/// territory radius of its tier as well as its own tile, and carries that Settlement on every tile of it - see <c>SettlementTierRules</c> and "Territory" in
/// <c>docs/design/settlements.md</c>. Ownership extinguishes every rival claim on the ground it takes.
/// </para>
/// </remarks>
internal class BuildingStructure(
    IStructureLifecycleWriter structureLifecycleWriter,
    IForceLifecycleWriter forceLifecycleWriter,
    IGameContextService gameContextService,
    ICampaignTerritoryReader campaignTerritoryReader,
    ITileTerritoryService tileTerritoryService,
    ISettlementCompletionService settlementCompletionService,
    ILogger<BuildingStructure> logger) : IEndCampaignTurnProcess
{
    /// <summary>
    /// The longest a builder will keep at a Settlement. One that would need longer to finish, starved or wounded down to too few hands, abandons it.
    /// </summary>
    private const int _MAX_TURNS_TO_COMPLETE = 10;

    public string ItemName => "Building Structure";

    public int ExecutionOrder => (int)EndCampaignTurnProcessOrder.BuildingStructure;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        // TODO: Construction is free. Nothing is spent to raise a Structure, so BuildPointsRequired is the only cost a building has. Materials and labour belong here once the asset
        //       bank exists to draw them from - see docs/design/settlements.md, "Asset banks". That is also why this process runs after Gathering: it is placed to be able
        //       to draw on what was just collected.
        // TODO: Rerun risk, the same one Gathering carries. The turn pipeline is not transactional, so if a later end-of-Turn process fails and the Turn is ended again,
        //       every Structure here advances a second time. Guard it (a per-Structure advanced-on-Turn stamp) once the pipeline's retry story is settled.
        // TODO: Nothing can be under construction on a battle map, because nothing builds there. The filter below says so rather than relying on it.

        ArgumentNullException.ThrowIfNull(context);

        if (context.PlayerId is null)
        {
            // The end of a Turn is always Player-scoped. A null here is a defect in the caller, and advancing every Player's construction would be worse than refusing.
            string error = $"{ItemName} was given an end-of-Turn context with no Player Id for Game Id {context.GameId}.";
            logger.LogError("{Error}", error);

            return error;
        }

        if (context.PlayerTurnId is not int playerTurnId)
        {
            // Every advance is recorded against the Turn, so without one there is nothing to stamp the history rows with and the work cannot be done honestly.
            string error = $"{ItemName} was given an end-of-Turn context with no Player Turn Id for Game Id {context.GameId}.";
            logger.LogError("{Error}", error);

            return error;
        }

        int playerId = context.PlayerId.Value;

        AscendantEmpireContext db = context.SharedDbContext;

        // Tracked, and with the catalogue row included: these are the entities ProgressAsync writes through, and the kind's BuildPointsRequired is half of what decides the step.
        List<StructureInstance> underConstruction = await db.StructureInstances
            .Include(structure => structure.Structure)
            .Where(structure => structure.GameId == context.GameId
                             && structure.OwnedByPlayerId == playerId
                             && structure.BattleMapTileId == null
                             && structure.RemovedOnTurnId == null)
            .WhereUnderConstruction()
            .ToListAsync();

        if (underConstruction.Count == 0)
        {
            return string.Empty;
        }

        int[] structureIds = [.. underConstruction.Select(structure => structure.Id)];

        // Tracked, because a builder is moved into its Settlement and removed, or released, when its Structure completes.
        Dictionary<int, UnitInstance> buildersByStructureId = await db.UnitInstances
            .Where(force => force.BuildingStructureInstanceId != null && structureIds.Contains(force.BuildingStructureInstanceId.Value))
            .ToDictionaryAsync(force => force.BuildingStructureInstanceId!.Value);

        int[] builderTemplateIds = [.. buildersByStructureId.Values.Select(builder => builder.UnitTemplateId).Distinct()];

        // Scalars only off the compiled template, which keeps this read off the EF complex types it owns - see docs/testing.md.
        Dictionary<int, (long PowerRaw, long CampaignMovementPointsRaw)> profilesByTemplateId = (await db.CompiledUnitTemplates
            .AsNoTracking()
            .Where(compiled => builderTemplateIds.Contains(compiled.UnitTemplateId))
            .Select(compiled => new { compiled.UnitTemplateId, compiled.Power, compiled.CampaignMovementPoints })
            .ToListAsync())
            .ToDictionary(compiled => compiled.UnitTemplateId, compiled => (compiled.Power, compiled.CampaignMovementPoints));

        List<string> failures = [];
        int advanced = 0;

        // Collected rather than written one at a time. Two Settlements completing in the same Turn can have overlapping territory, and staging two claim stubs with the
        // same composite key is a change-tracking exception; one accumulated delta cannot do that, because TerritoryChanges is keyed by tile and by (tile, Player).
        List<StructureInstance> completedStructures = [];
        List<(StructureInstance Structure, UnitInstance Builder)> completedBuilds = [];

        // Only a Settlement's builder gives up on a slow build.
        Dictionary<int, int> settlementIdsByStructureId = await db.Settlements
            .AsNoTracking()
            .Where(settlement => structureIds.Contains(settlement.StructureInstanceId))
            .ToDictionaryAsync(settlement => settlement.StructureInstanceId, settlement => settlement.Id);

        int abandoned = 0;

        foreach (StructureInstance structure in underConstruction)
        {
            // Nobody is building it, so it is discontinued and stays where it stopped.
            if (!buildersByStructureId.TryGetValue(structure.Id, out UnitInstance? builder))
            {
                continue;
            }

            if (settlementIdsByStructureId.TryGetValue(structure.Id, out int settlementId) && IsTooSlowToFinish(structure, builder, profilesByTemplateId))
            {
                string? abandonFailure = await AbandonConstructionAsync(db, context, structure, settlementId, builder, playerTurnId);

                if (abandonFailure is not null)
                {
                    failures.Add(abandonFailure);
                }
                else
                {
                    abandoned++;
                }

                continue;
            }

            long buildPointsRequired = structure.Structure.BuildPointsRequired;

            long pointsPerTurn = RecalculateRate(db, structure, builder, profilesByTemplateId);

            // One Turn's work added to what is already done, and the writer clamps it to the total. Nothing to build means nothing to add: a marker rather than a
            // building - the totem pole is authored this way - asks for its own total of 0, which the writer reads as finished.
            long target = buildPointsRequired <= 0
                ? 0
                : structure.BuildPointsProgress + pointsPerTurn;

            // Exact, and decided the same way the writer decides it. A build now takes CalculateTurnsToComplete Turns and no fewer, where the old percentage step
            // finished a Turn early whenever the work did not divide evenly into the rate.
            bool isNowComplete = target >= buildPointsRequired;

            ServiceResultBase progressResult = await structureLifecycleWriter.ProgressAsync(db, structure, target, playerTurnId);

            if (progressResult.HasSucceeded == false)
            {
                // One Structure failing must not cost the Player the rest of their construction, nor stop the Turn ending: the pipeline reports the message and carries on.
                logger.LogWarning("Could not advance construction on Structure Instance Id {StructureInstanceId} in Game Id {GameId}: {Errors}",
                    structure.Id, context.GameId, string.Join("; ", progressResult.Errors));

                failures.Add($"Structure {structure.Id}: {string.Join("; ", progressResult.Errors)}");

                continue;
            }

            advanced++;

            if (isNowComplete)
            {
                completedStructures.Add(structure);
                completedBuilds.Add((structure, builder));
            }
        }

        await AssertTerritoryForCompletedStructuresAsync(db, context.GameId, completedStructures);

        List<BuilderCargo> builderCargo = [];
        List<BuilderPeople> builderPeople = [];

        foreach ((StructureInstance structure, UnitInstance builder) in completedBuilds)
        {
            // Only founding a Settlement takes its builder in; any other Structure leaves its builder free to carry on.
            if (settlementIdsByStructureId.ContainsKey(structure.Id) == false)
            {
                builder.BuildingStructureInstanceId = null;

                continue;
            }

            // Read first, because removing the builder removes its cargo bank and its people.
            List<BuilderCargo> cargo = await ReadCargoAsync(db, structure.Id, builder.Id);
            var people = new BuilderPeople(structure.Id, builder.PopulationAssetId, builder.NationalityPlayerId, builder.ControlledSinceRound, builder.HealthyCount, builder.InjuredCount);
            string? failure = await MoveBuilderIntoSettlementAsync(db, structure, builder, playerTurnId);

            if (failure is not null)
            {
                // A builder that was released instead still holds its cargo and its people.
                failures.Add(failure);

                continue;
            }

            builderCargo.AddRange(cargo);
            builderPeople.Add(people);
        }

        // Setting up a Settlement takes several saves, so they and the completion that calls for them land together. A failure rolls the whole step back, which leaves it
        // clean to run again rather than leaving a finished Settlement with no bank. Inside a caller's transaction, that rollback is theirs.
        await using IDbContextTransaction? ownTransaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync() : null;

        await db.SaveChangesAsync();

        if (completedStructures.Count > 0)
        {
            int[] completedStructureIds = [.. completedStructures.Select(structure => structure.Id)];
            ServiceResultBase setUpResult = await settlementCompletionService.SetUpCompletedSettlementsAsync(db, context.GameId, playerId, completedStructureIds, builderCargo, builderPeople);

            if (setUpResult.HasSucceeded == false)
            {
                string errors = string.Join("; ", setUpResult.Errors);
                logger.LogError("Could not set up the settlements Player Id {PlayerId} completed in Game Id {GameId}, so no construction was saved: {Errors}",
                    playerId, context.GameId, errors);

                return $"The completed settlements could not be set up, so no construction was saved: {errors}";
            }
        }

        if (ownTransaction is not null)
        {
            await ownTransaction.CommitAsync();
        }

        logger.LogInformation("Advanced construction on {Advanced} structure(s) for Player Id {PlayerId} in Game Id {GameId}; {Completed} completed, {Abandoned} abandoned, {Failed} failed.",
            advanced, playerId, context.GameId, completedStructures.Count, abandoned, failures.Count);

        if (failures.Count > 0)
        {
            return $"{failures.Count} structure(s) could not be advanced: {string.Join(" | ", failures)}";
        }

        // Silence is success. The pipeline reads any non-empty return as a failure and stops the Turn there, so a step that
        // reported what it did would abort every step after it - see TurnServicePipeline. What was advanced is logged above.
        return string.Empty;
    }

    /// <summary>
    /// Works out this Turn's rate from the builder as it stands now, and stores it on the Structure.
    /// </summary>
    /// <remarks>
    /// From the movement the builder ends the Turn with, so one that never moves builds at its full rate and the founding Turn uses what the founder had left. A builder
    /// whose compiled template is missing keeps the stored rate rather than stalling the build.
    /// </remarks>
    private long RecalculateRate(
        AscendantEmpireContext db,
        StructureInstance structure,
        UnitInstance builder,
        IReadOnlyDictionary<int, (long PowerRaw, long CampaignMovementPointsRaw)> profilesByTemplateId)
    {
        if (!profilesByTemplateId.TryGetValue(builder.UnitTemplateId, out (long PowerRaw, long CampaignMovementPointsRaw) profile))
        {
            logger.LogError("Builder Unit Instance Id {UnitInstanceId} has no compiled unit template, so Structure Instance Id {StructureInstanceId} kept its stored rate.",
                builder.Id, structure.Id);

            return Math.Max(structure.BuildPointsPerTurn, ConstructionRateCalculator.MINIMUM_BUILD_POINTS_PER_TURN_RAW);
        }

        long rate = ConstructionRateCalculator.CalculateBuildPointsPerTurn(
            bodyPowerRaw: profile.PowerRaw,
            healthyCount: builder.HealthyCount,
            campaignMovementRemainingRaw: builder.CampaignMovementRemaining,
            campaignMovementPointsRaw: profile.CampaignMovementPointsRaw);

        // Init-only, so written through the entry.
        db.Entry(structure).Property(s => s.BuildPointsPerTurn).CurrentValue = rate;

        return rate;
    }

    /// <summary>
    /// Whether the builder, as it stands now, would need more than <see cref="_MAX_TURNS_TO_COMPLETE"/> Turns to finish what is left.
    /// </summary>
    /// <remarks>
    /// Estimated the way the toolbar estimates it: this Turn at the movement the builder has left, every later Turn a full one. A builder whose compiled template is
    /// missing cannot be estimated, so it is left building rather than abandoned on a guess.
    /// </remarks>
    private static bool IsTooSlowToFinish(
        StructureInstance structure,
        UnitInstance builder,
        IReadOnlyDictionary<int, (long PowerRaw, long CampaignMovementPointsRaw)> profilesByTemplateId)
    {
        long buildPointsRemaining = structure.Structure.BuildPointsRequired - structure.BuildPointsProgress;

        if (buildPointsRemaining <= 0 || !profilesByTemplateId.TryGetValue(builder.UnitTemplateId, out (long PowerRaw, long CampaignMovementPointsRaw) profile))
        {
            return false;
        }

        int turnsToComplete = ConstructionRateCalculator.EstimateTurnsToComplete(
            buildPointsRemainingRaw: buildPointsRemaining,
            bodyPowerRaw: profile.PowerRaw,
            healthyCount: builder.HealthyCount,
            campaignMovementRemainingRaw: builder.CampaignMovementRemaining,
            campaignMovementPointsRaw: profile.CampaignMovementPointsRaw);

        return turnsToComplete > _MAX_TURNS_TO_COMPLETE;
    }

    /// <summary>
    /// Removes a Settlement's builder that has given up, leaving its Structure discontinued where it stopped, and tells the owner.
    /// </summary>
    /// <returns>Null on success, otherwise the failure to report.</returns>
    /// <remarks>
    /// <para>
    /// Absorbed rather than destroyed, so watchers are not told of a force lost on top of the abandonment; its cargo bank goes with it. The Structure and its Settlement are left as they are, earning nothing
    /// this Turn, so the site reads as discontinued and stays there to be taken up again.
    /// </para>
    /// <para>
    /// A builder that cannot be removed is left building, and is weighed again next Turn.
    /// </para>
    /// </remarks>
    private async Task<string?> AbandonConstructionAsync(
        AscendantEmpireContext db,
        TurnPipelineContextData context,
        StructureInstance structure,
        int settlementId,
        UnitInstance builder,
        int playerTurnId)
    {
        ServiceResultBase absorbResult = await forceLifecycleWriter.AbsorbAsync(db, builder, playerTurnId);

        if (absorbResult.HasSucceeded == false)
        {
            logger.LogWarning("Could not remove builder Unit Instance Id {UnitInstanceId}, which was abandoning Structure Instance Id {StructureInstanceId}: {Errors}",
                builder.Id, structure.Id, string.Join("; ", absorbResult.Errors));

            return $"Builder {builder.Id}: {string.Join("; ", absorbResult.Errors)}";
        }

        builder.BuildingStructureInstanceId = null;

        await ForceOrderClearance.ClearAsync(db, builder.Id, CancellationToken.None);

        db.PlayerNotifications.Add(new PlayerNotification
        {
            GameId = context.GameId,
            PlayerId = structure.OwnedByPlayerId,
            RoundNumber = context.CurrentRoundNumber,
            NotificationType = PlayerNotificationType.SettlementConstructionAbandoned,
            SubjectType = PlayerNotificationSubjectType.Settlement,
            SubjectId = settlementId
        });

        logger.LogInformation("Builder Unit Instance Id {UnitInstanceId} abandoned Structure Instance Id {StructureInstanceId} at {BuildPointsProgress} build points.",
            builder.Id, structure.Id, structure.BuildPointsProgress);

        return null;
    }

    /// <summary>
    /// What a builder is carrying, or nothing where it has no cargo bank.
    /// </summary>
    private static async Task<List<BuilderCargo>> ReadCargoAsync(AscendantEmpireContext db, int structureInstanceId, int builderId)
    {
        return await db.AssetBankBalances
            .AsNoTracking()
            .Where(balance => balance.Bank.UnitInstanceId == builderId)
            .Select(balance => new BuilderCargo(structureInstanceId, balance.AssetId, balance.Quantity))
            .ToListAsync();
    }

    /// <summary>
    /// Removes the builder of a finished Settlement from the map, so its people can be handed on to become its population.
    /// </summary>
    /// <returns>Null on success, otherwise the failure to report.</returns>
    /// <remarks>
    /// <para>
    /// The people are counted as the builder stands now, its wounded arriving as the Settlement's sick. The builder's order rows are cleared too, since a completed split's audit record still names it and its foreign key would refuse the deletion; all of it is
    /// staged, so the order it is staged in does not matter.
    /// </para>
    /// <para>
    /// A builder that cannot be removed is released instead and its people are not moved in: counted twice, or locked to a finished site nothing will process again,
    /// would both be worse than a Settlement that opens empty.
    /// </para>
    /// </remarks>
    private async Task<string?> MoveBuilderIntoSettlementAsync(AscendantEmpireContext db, StructureInstance structure, UnitInstance builder, int playerTurnId)
    {
        ServiceResultBase absorbResult = await forceLifecycleWriter.AbsorbAsync(db, builder, playerTurnId);

        if (absorbResult.HasSucceeded == false)
        {
            builder.BuildingStructureInstanceId = null;

            logger.LogWarning("Could not remove builder Unit Instance Id {UnitInstanceId} of completed Structure Instance Id {StructureInstanceId}, so it was released: {Errors}",
                builder.Id, structure.Id, string.Join("; ", absorbResult.Errors));

            return $"Builder {builder.Id}: {string.Join("; ", absorbResult.Errors)}";
        }

        await ForceOrderClearance.ClearAsync(db, builder.Id, CancellationToken.None);

        return null;
    }

    /// <summary>
    /// Makes every Structure that finished this Turn assert over its ground, as its catalogue entry says it does.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A finished Structure asserting over its ground is the design's own rule - see "Structures" and "Founding a Settlement or finishing a structure" in
    /// <c>docs/design/campaign-map/tile-ownership.md</c>. What it asserts comes from <c>Structure.Asserts</c>, and how far it reaches comes from the tier of the
    /// Settlement it belongs to, so neither is decided here.
    /// </para>
    /// <para>
    /// <b>Ownership extinguishes every rival claim on the ground it takes, and does so now rather than at the end of the Round.</b> The two never coexist on a tile, and
    /// a Round of them coexisting would be visible: the map read would report the tile Owned while still naming the rival claimants, and the client would draw a rival's
    /// claim border inside somebody's territory.
    /// </para>
    /// <para>
    /// Staged on the caller's context through the same writer the per-Round pass uses, so it is saved with the construction that produced it and "ownership trumps claim"
    /// is spent in exactly one place in the codebase.
    /// </para>
    /// </remarks>
    private async Task AssertTerritoryForCompletedStructuresAsync(AscendantEmpireContext db, int gameId, IReadOnlyCollection<StructureInstance> completedStructures)
    {
        if (completedStructures.Count == 0)
        {
            return;
        }

        ServiceResultBase.ServiceResult<IReadOnlyCollection<GameContext>> gameContexts = await gameContextService.GetGameContexts(gameId, playerId: null, CancellationToken.None);
        GameContext? game = gameContexts.SuccessValue?.FirstOrDefault();

        if (game is null)
        {
            // Without the map's shape there is no way to work out a radius, and guessing one would move borders. Logged rather than thrown: the construction itself is
            // already done and correct, and a Turn must still be able to end.
            logger.LogError("Game Id {GameId} has no in-progress context, so the territory of {Count} completed Structure(s) was not asserted.",
                gameId, completedStructures.Count);

            return;
        }

        CampaignMapGeometry geometry = CampaignMapGeometry.From(game);

        // What each completed Structure asserts, and over which tiles, worked out before anything is loaded so the tiles can be read in one query.
        List<(StructureInstance Structure, int? SettlementId, IReadOnlyCollection<Coord> Tiles)> assertions = [];

        foreach (StructureInstance structure in completedStructures)
        {
            var settlement = await db.Settlements
                .Where(s => s.StructureInstanceId == structure.Id)
                .Select(s => new { s.Id, s.Tier })
                .FirstOrDefaultAsync();

            int radius = GetTerritoryRadius(structure, settlement?.Tier);

            Coord location;

            try
            {
                location = geometry.GetCoord(structure.CampaignMapTileId);
            }
            catch (ArgumentOutOfRangeException)
            {
                // A Structure standing on a tile outside this Game's block is a hole in the data rather than anything the Turn did.
                logger.LogError("Structure Instance Id {StructureInstanceId} completed on Campaign Map Tile Id {TileId}, which is not on Game Id {GameId}'s map, so no territory was asserted.",
                    structure.Id, structure.CampaignMapTileId, gameId);

                continue;
            }

            assertions.Add((structure, settlement?.Id, StructureAssertionRules.GetAssertedTiles(location, radius, geometry)));
        }

        if (assertions.Count == 0)
        {
            return;
        }

        int[] tileIds = [.. assertions
            .SelectMany(assertion => assertion.Tiles)
            .Select(geometry.GetCampaignMapId)
            .Distinct()];

        IReadOnlyCollection<TerritoryTile> tiles = await campaignTerritoryReader.GetTilesAsync(db, gameId, tileIds);

        if (tiles.Count == 0)
        {
            logger.LogError("None of the {TileCount} tile(s) asserted over by {Count} completed Structure(s) exist in Game Id {GameId}, so no territory was asserted.",
                tileIds.Length, assertions.Count, gameId);

            return;
        }

        TerritoryChanges changes = BuildAssertionChanges(geometry, tiles, assertions);

        if (changes.IsEmpty)
        {
            return;
        }

        ServiceResultBase applied = await tileTerritoryService.ApplyAsync(db, gameId, changes);

        if (applied.HasSucceeded == false)
        {
            logger.LogError("Could not write the territory of {Count} completed Structure(s) in Game Id {GameId}: {Errors}",
                assertions.Count, gameId, string.Join("; ", applied.Errors));
        }
    }

    /// <summary>
    /// Turns every completed Structure's assertion into one accumulated diff.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Run through a <see cref="TerritoryWorkingSet"/> rather than assembled by hand, so the assertions see each other: where two Settlements' territory overlaps, the
    /// second reads what the first already took and passes over it, and "ownership trumps claim" happens in the same place it happens for the per-Round pass.
    /// </para>
    /// <para>
    /// <b>A tile already owned through another Settlement is forfeited</b>, the owner's own Settlements included, so a village planted too close wraps around its
    /// neighbour rather than taking ground from it. Owned land carrying no Settlement is still taken into the new one.
    /// </para>
    /// </remarks>
    private static TerritoryChanges BuildAssertionChanges(
        CampaignMapGeometry geometry,
        IReadOnlyCollection<TerritoryTile> tiles,
        IReadOnlyCollection<(StructureInstance Structure, int? SettlementId, IReadOnlyCollection<Coord> Tiles)> assertions)
    {
        // A partial map: only the tiles being asserted over. That is all these writes touch, and the working set never walks off them.
        TerritoryMap map = TerritoryMap.Create(geometry, tiles);

        int[] playerIds = [.. assertions.Select(assertion => assertion.Structure.OwnedByPlayerId).Distinct()];
        TerritoryWorkingSet working = TerritoryWorkingSet.From(map, playerIds);

        foreach ((StructureInstance structure, int? settlementId, IReadOnlyCollection<Coord> assertedTiles) in assertions)
        {
            int playerId = structure.OwnedByPlayerId;

            foreach (Coord coord in assertedTiles)
            {
                (int X, int Y) key = (coord.X, coord.Y);
                TerritoryTile? tile = map.Get(key);

                if (tile is null)
                {
                    continue;
                }

                if (structure.Structure.Asserts == StructureAssertion.Owned)
                {
                    bool heldByAnotherSettlement = working.GetSettlement(key) is int heldBy && heldBy != settlementId;

                    if (heldByAnotherSettlement == false && TerritoryClaimability.CanOwn(tile, working.GetOwner(key), playerId))
                    {
                        // The Settlement rides on every tile of its territory, not just the one the Structure stands on, which is what lets a Settlement-scoped modifier reach them.
                        working.AssertOwnership(key, playerId, settlementId);
                    }

                    continue;
                }

                if (TerritoryClaimability.CanClaim(tile, working.GetOwner(key), playerId))
                {
                    working.AssertClaim(key, playerId);
                }
            }
        }

        return working.ToChanges();
    }

    /// <summary>
    /// How far out a completed Structure asserts: 0 for one that is nobody's Settlement, otherwise its tier's radius.
    /// </summary>
    /// <remarks>
    /// A watch tower asserts over the ground it stands on and carries no Settlement, so no Settlement-scoped modifier applies to it. A tier with no authored radius is
    /// logged and treated as the single tile, because growth is not built and a loud log beats a silent guess at how much ground a grown city should take.
    /// </remarks>
    private int GetTerritoryRadius(StructureInstance structure, SettlementTier? tier)
    {
        if (tier is not SettlementTier settlementTier)
        {
            return 0;
        }

        if (SettlementTierRules.TryGetTerritoryRadius(settlementTier, out int radius))
        {
            return radius;
        }

        logger.LogWarning("Settlement tier {Tier} has no authored territory radius, so Structure Instance Id {StructureInstanceId} asserted over its own tile only.",
            settlementTier, structure.Id);

        return 0;
    }
}
