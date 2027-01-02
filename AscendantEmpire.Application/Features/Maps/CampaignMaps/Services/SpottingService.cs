using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;

/// <inheritdoc cref="ISpottingService" />
internal class SpottingService(
    ILogger<SpottingService> logger,
    ISightDataReader sightDataReader,
    IFieldOfViewService fieldOfViewService,
    IWitnessService witnessService,
    ICoalitionResolver coalitionResolver) : ISpottingService
{
    private const long _MOVER_PROBE_KEY = 1;

    /// <inheritdoc />
    public async Task<ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>> ReconcileRoundAsync(AscendantEmpireContext context, int gameId, int roundNumber, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, gameId, cancelToken);

        if (geometry is null)
        {
            string error = $"Game Id {gameId} was not found while reconciling spotted Forces.";
            logger.LogWarning("Game Id {GameId} was not found while reconciling spotted Forces.", gameId);
            return ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.NotFound(error);
        }

        long gameSeed = await GetGameSeedAsync(context, gameId, cancelToken);
        IReadOnlyCollection<VisionCoalition> coalitions = await coalitionResolver.ResolveAsync(context, gameId, cancelToken);
        Dictionary<int, List<PlayerSpottedForce>> rowsByCommandId = await GetRowsByCommandIdAsync(context, gameId, cancelToken);
        var stamp = new SpotStamp(roundNumber, PlayerTurnId: null, TurnSequence: 0);

        // A Player in no coalition watches nothing, so nothing they had spotted is still in their Sight.
        HashSet<int> watchingPlayerIds = [.. coalitions.SelectMany(coalition => coalition.MemberPlayerIds)];
        RemoveRows(context, rowsByCommandId, (_, row) => watchingPlayerIds.Contains(row.PlayerId) == false);

        List<ObserverFieldOfView> allViews = [];

        foreach (VisionCoalition coalition in coalitions)
        {
            ServiceResult<IReadOnlyCollection<ObserverFieldOfView>> viewsResult = await GetCoalitionViewsAsync(context, gameId, geometry, coalition, movedUnitIds: [], destination: null, cancelToken);

            if (viewsResult.HasSucceeded == false)
            {
                return viewsResult;
            }

            IReadOnlyCollection<ObserverFieldOfView> views = viewsResult.SuccessValue!;
            allViews.AddRange(views);

            Dictionary<int, List<CandidateUnit>> unitsInSightByCommandId = await GetEnemyForcesInSightAsync(context, gameId, coalition, views, cancelToken);

            RemoveRows(context, rowsByCommandId, (commandId, row) => unitsInSightByCommandId.ContainsKey(commandId) == false && coalition.MemberPlayerIds.Contains(row.PlayerId));

            await RollForForcesInSightAsync(context, gameId, gameSeed, geometry, coalition, unitsInSightByCommandId, views, rowsByCommandId, stamp, cancelToken);
        }

        return ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed(allViews);
    }

    /// <inheritdoc />
    public async Task<ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>> RollOnStepAsync(AscendantEmpireContext context, SpottingStep step, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(step);

        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, step.GameId, cancelToken);

        if (geometry is null)
        {
            string error = $"Game Id {step.GameId} was not found while rolling to spot a step.";
            logger.LogWarning("Game Id {GameId} was not found while rolling to spot a step.", step.GameId);
            return ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.NotFound(error);
        }

        long gameSeed = await GetGameSeedAsync(context, step.GameId, cancelToken);
        IReadOnlyCollection<VisionCoalition> coalitions = await coalitionResolver.ResolveAsync(context, step.GameId, cancelToken);
        VisionCoalition? actingCoalition = coalitions.FirstOrDefault(coalition => coalition.MemberPlayerIds.Contains(step.ActingPlayerId));
        Dictionary<int, List<PlayerSpottedForce>> rowsByCommandId = await GetRowsByCommandIdAsync(context, step.GameId, cancelToken);
        var stamp = new SpotStamp(step.RoundNumber, step.PlayerTurnId, step.TurnSequence);

        List<CandidateUnit> moverUnits = await GetForceUnitsAsync(context, step.GameId, step.MovedCommandId, cancelToken);

        ServiceResultBase moverResult = await RollForMoverAsync(context, step, geometry, gameSeed, actingCoalition, moverUnits, rowsByCommandId, stamp, cancelToken);

        if (moverResult.HasSucceeded == false)
        {
            return ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Fail(moverResult.Errors);
        }

        if (actingCoalition is null)
        {
            return ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed([]);
        }

        int[] movedUnitIds = [.. moverUnits.Select(unit => unit.Id)];

        ServiceResult<IReadOnlyCollection<ObserverFieldOfView>> viewsResult = await GetCoalitionViewsAsync(context, step.GameId, geometry, actingCoalition, movedUnitIds, step.Destination, cancelToken);

        if (viewsResult.HasSucceeded == false)
        {
            return viewsResult;
        }

        IReadOnlyCollection<ObserverFieldOfView> views = viewsResult.SuccessValue!;
        Dictionary<int, List<CandidateUnit>> unitsInSightByCommandId = await GetEnemyForcesInSightAsync(context, step.GameId, actingCoalition, views, cancelToken);

        await RollForForcesInSightAsync(context, step.GameId, gameSeed, geometry, actingCoalition, unitsInSightByCommandId, views, rowsByCommandId, stamp, cancelToken);

        return ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed(views);
    }

    /// <inheritdoc />
    public async Task CopySpottingAsync(
        AscendantEmpireContext context,
        int gameId,
        int originalCommandId,
        IReadOnlyCollection<int> resultingCommandIds,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(resultingCommandIds);

        List<PlayerSpottedForce> originalRows = await context.PlayerSpottedForces
            .AsNoTracking()
            .Where(row => row.GameId == gameId && row.CommandId == originalCommandId)
            .ToListAsync(cancelToken);

        context.PlayerSpottedForces.AddRange(resultingCommandIds
            .Where(commandId => commandId != originalCommandId)
            .SelectMany(commandId => originalRows.Select(row => new PlayerSpottedForce
            {
                GameId = gameId,
                PlayerId = row.PlayerId,
                CommandId = commandId,
                SpottedAtRound = row.SpottedAtRound,
                SpottedOnPlayerTurnId = row.SpottedOnPlayerTurnId,
                SpottedAtTurnSequence = row.SpottedAtTurnSequence,
                AnsweredAtRound = row.AnsweredAtRound
            })));
    }

    /// <summary>
    /// Every other coalition that can see the moved Force at its destination rolls for it, using the witness service's search rather than each coalition's whole view.
    /// </summary>
    private async Task<ServiceResultBase> RollForMoverAsync(
        AscendantEmpireContext context,
        SpottingStep step,
        CampaignMapGeometry geometry,
        long gameSeed,
        VisionCoalition? actingCoalition,
        List<CandidateUnit> moverUnits,
        Dictionary<int, List<PlayerSpottedForce>> rowsByCommandId,
        SpotStamp stamp,
        CancellationToken cancelToken)
    {
        if (moverUnits.Count == 0)
        {
            return ServiceResultBase.Succeed();
        }

        var query = new WitnessQuery
        {
            GameId = step.GameId,
            PlayerTurnId = step.PlayerTurnId,
            ExcludedPlayerIds = actingCoalition?.MemberPlayerIds ?? [step.ActingPlayerId],
            Probes = [new WitnessProbe { Key = _MOVER_PROBE_KEY, Location = step.Destination, TurnSequence = step.TurnSequence }]
        };

        ServiceResult<IReadOnlyDictionary<long, IReadOnlyCollection<WitnessingCoalition>>> witnessResult = await witnessService.FindWitnessesAsync(context, query, cancelToken);

        if (witnessResult.HasSucceeded == false || witnessResult.SuccessValue is null)
        {
            const string error = "Could not work out who could see the Force that stepped.";
            logger.LogWarning("Could not work out who could see Command Id {CommandId} step in Game Id {GameId}.", step.MovedCommandId, step.GameId);
            return ServiceResultBase.Fail(witnessResult.Errors.Prepend(error));
        }

        IReadOnlyCollection<WitnessingCoalition> witnessingCoalitions = witnessResult.SuccessValue.GetValueOrDefault(_MOVER_PROBE_KEY) ?? [];

        if (witnessingCoalitions.Count == 0)
        {
            return ServiceResultBase.Succeed();
        }

        int destinationTileId = geometry.GetCampaignMapId(step.Destination);
        IReadOnlyDictionary<(int X, int Y), SightTerrain> terrain = await sightDataReader.GetTerrainAsync(context, step.GameId, [destinationTileId], cancelToken);

        if (terrain.TryGetValue((step.Destination.X, step.Destination.Y), out SightTerrain? destinationTerrain) == false)
        {
            string error = $"The tile at ({step.Destination.X}, {step.Destination.Y}) has no terrain in Game Id {step.GameId}.";
            logger.LogWarning("The tile at ({X}, {Y}) has no terrain in Game Id {GameId}.", step.Destination.X, step.Destination.Y, step.GameId);
            return ServiceResultBase.Fail(error);
        }

        TemplateTraits traits = await GetTemplateTraitsAsync(context, moverUnits, cancelToken);
        SpottingSubject subject = BuildSubject(step.MovedCommandId, moverUnits, destinationTerrain, traits);

        foreach (WitnessingCoalition witnessing in witnessingCoalitions)
        {
            var coalition = new VisionCoalition(witnessing.CoalitionId, witnessing.MemberPlayerIds);

            SpottingWatcher[] watchers = [.. witnessing.Witnesses.Select(witness => new SpottingWatcher(witness.RecordType, witness.HealthyTroops, witness.Detection, witness.Distance, witness.MovementModes))];

            ShareOrRollSpotting(context, step.GameId, gameSeed, coalition, subject, watchers, rowsByCommandId, stamp);
        }

        return ServiceResultBase.Succeed();
    }

    /// <summary>
    /// Rolls a coalition for every Force in its Sight that none of its members has spotted, and shares a spotting one member already has with the rest.
    /// </summary>
    private async Task RollForForcesInSightAsync(
        AscendantEmpireContext context,
        int gameId,
        long gameSeed,
        CampaignMapGeometry geometry,
        VisionCoalition coalition,
        Dictionary<int, List<CandidateUnit>> unitsInSightByCommandId,
        IReadOnlyCollection<ObserverFieldOfView> views,
        Dictionary<int, List<PlayerSpottedForce>> rowsByCommandId,
        SpotStamp stamp,
        CancellationToken cancelToken)
    {
        if (unitsInSightByCommandId.Count == 0)
        {
            return;
        }

        Dictionary<int, List<(ObserverFieldOfView View, SightTerrain Tile)>> watchersByTileId = [];

        foreach (ObserverFieldOfView view in views)
        {
            foreach (SightTerrain tile in view.SeenTiles)
            {
                if (watchersByTileId.TryGetValue(tile.CampaignMapId, out var watchers) == false)
                {
                    watchers = [];
                    watchersByTileId[tile.CampaignMapId] = watchers;
                }

                watchers.Add((view, tile));
            }
        }

        TemplateTraits traits = await GetTemplateTraitsAsync(context, unitsInSightByCommandId.Values.SelectMany(units => units), cancelToken);

        foreach ((int commandId, List<CandidateUnit> units) in unitsInSightByCommandId)
        {
            int tileId = units[0].CampaignMapTileId;
            List<(ObserverFieldOfView View, SightTerrain Tile)> watchersOfTile = watchersByTileId[tileId];
            Coord location = geometry.GetCoord(tileId);

            SpottingWatcher[] watchers =
            [
                .. watchersOfTile.Select(entry => new SpottingWatcher(
                    entry.View.Observer.RecordType,
                    entry.View.Observer.HealthyTroops,
                    entry.View.Observer.Detection,
                    geometry.GetDistance(entry.View.Observer.Location, location),
                    entry.View.Observer.MovementModes))
            ];

            SpottingSubject subject = BuildSubject(commandId, units, watchersOfTile[0].Tile, traits);

            ShareOrRollSpotting(context, gameId, gameSeed, coalition, subject, watchers, rowsByCommandId, stamp);
        }
    }

    /// <summary>
    /// Brings every member of the coalition up to date on one Force: nothing if all have spotted it, the earliest spot time shared if some have, otherwise a roll.
    /// </summary>
    /// <remarks>
    /// Sharing rather than re-rolling keeps a coalition's members agreed on whether and when they spotted the Force, so a new ally learns of it without the
    /// coalition getting a second chance.
    /// </remarks>
    private static void ShareOrRollSpotting(
        AscendantEmpireContext context,
        int gameId,
        long gameSeed,
        VisionCoalition coalition,
        SpottingSubject subject,
        IReadOnlyCollection<SpottingWatcher> watchers,
        Dictionary<int, List<PlayerSpottedForce>> rowsByCommandId,
        SpotStamp stamp)
    {
        if (rowsByCommandId.TryGetValue(subject.CommandId, out List<PlayerSpottedForce>? forceRows) == false)
        {
            forceRows = [];
            rowsByCommandId[subject.CommandId] = forceRows;
        }

        List<PlayerSpottedForce> spottedBy = [.. forceRows.Where(row => coalition.MemberPlayerIds.Contains(row.PlayerId))];

        if (spottedBy.Count == coalition.MemberPlayerIds.Count)
        {
            return;
        }

        SpotStamp spottedAt;

        if (spottedBy.Count > 0)
        {
            PlayerSpottedForce earliest = spottedBy
                .OrderBy(row => row.SpottedAtRound)
                .ThenBy(row => row.SpottedOnPlayerTurnId ?? 0)
                .ThenBy(row => row.SpottedAtTurnSequence)
                .First();

            spottedAt = new SpotStamp(earliest.SpottedAtRound, earliest.SpottedOnPlayerTurnId, earliest.SpottedAtTurnSequence);
        }
        else if (SpottingRules.IsSpotted(gameSeed, stamp.Round, coalition.MemberPlayerIds.Min(), subject, watchers))
        {
            spottedAt = stamp;
        }
        else
        {
            return;
        }

        foreach (int memberPlayerId in coalition.MemberPlayerIds.Where(memberPlayerId => spottedBy.Exists(row => row.PlayerId == memberPlayerId) == false))
        {
            var row = new PlayerSpottedForce
            {
                GameId = gameId,
                PlayerId = memberPlayerId,
                CommandId = subject.CommandId,
                SpottedAtRound = spottedAt.Round,
                SpottedOnPlayerTurnId = spottedAt.PlayerTurnId,
                SpottedAtTurnSequence = spottedAt.TurnSequence
            };

            context.PlayerSpottedForces.Add(row);
            forceRows.Add(row);
        }
    }

    /// <summary>
    /// The Game's spotted rows, grouped by the Force they are about, so each Force's rows are found without scanning every row.
    /// </summary>
    private static async Task<Dictionary<int, List<PlayerSpottedForce>>> GetRowsByCommandIdAsync(AscendantEmpireContext context, int gameId, CancellationToken cancelToken)
    {
        List<PlayerSpottedForce> rows = await context.PlayerSpottedForces.Where(row => row.GameId == gameId).ToListAsync(cancelToken);

        return rows.GroupBy(row => row.CommandId).ToDictionary(group => group.Key, group => group.ToList());
    }

    /// <summary>
    /// Deletes the rows that match, and drops them from the index so later decisions in the same pass do not count them.
    /// </summary>
    private static void RemoveRows(AscendantEmpireContext context, Dictionary<int, List<PlayerSpottedForce>> rowsByCommandId, Func<int, PlayerSpottedForce, bool> shouldRemove)
    {
        foreach ((int commandId, List<PlayerSpottedForce> forceRows) in rowsByCommandId)
        {
            List<PlayerSpottedForce> removed = [.. forceRows.Where(row => shouldRemove(commandId, row))];

            context.PlayerSpottedForces.RemoveRange(removed);
            forceRows.RemoveAll(removed.Contains);
        }
    }

    /// <summary>
    /// The fields of view of every member's Observers, with the moved Units' own Observers placed at the destination.
    /// </summary>
    private async Task<ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>> GetCoalitionViewsAsync(
        AscendantEmpireContext context,
        int gameId,
        CampaignMapGeometry geometry,
        VisionCoalition coalition,
        IReadOnlyCollection<int> movedUnitIds,
        Coord? destination,
        CancellationToken cancelToken)
    {
        List<SightObserver> observers = [];

        foreach (int memberPlayerId in coalition.MemberPlayerIds)
        {
            IReadOnlyCollection<SightObserver> memberObservers = await sightDataReader.GetPlayerObserversAsync(context, gameId, memberPlayerId, cancelToken);

            observers.AddRange(memberObservers.Select(observer => destination is Coord moved && observer.RecordType == RecordType.Unit && movedUnitIds.Contains(observer.Id)
                ? observer with { Location = moved }
                : observer));
        }

        return await fieldOfViewService.GetFieldOfViewAsync(context, gameId, geometry, observers, cancelToken);
    }

    /// <summary>
    /// Every living Force of a Player outside the coalition standing on a tile the coalition sees, grouped into Forces.
    /// </summary>
    private static async Task<Dictionary<int, List<CandidateUnit>>> GetEnemyForcesInSightAsync(
        AscendantEmpireContext context,
        int gameId,
        VisionCoalition coalition,
        IReadOnlyCollection<ObserverFieldOfView> views,
        CancellationToken cancelToken)
    {
        int[] seenTileIds = [.. views.SelectMany(view => view.SeenTiles).Select(tile => tile.CampaignMapId).Distinct()];

        if (seenTileIds.Length == 0)
        {
            return [];
        }

        int[] memberPlayerIds = [.. coalition.MemberPlayerIds];

        List<CandidateUnit> units = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == gameId)
            .Where(unit => memberPlayerIds.Contains(unit.PlayerId) == false)
            .Where(unit => unit.HealthyCount + unit.InjuredCount > 0)
            .Where(unit => seenTileIds.Contains(unit.CampaignMapTileId))
            .Select(unit => new CandidateUnit(
                unit.Id,
                unit.CommandId,
                unit.CampaignMapTileId,
                unit.HealthyCount,
                unit.InjuredCount,
                unit.UnitTemplateId,
                unit.CampaignMovementRemaining,
                unit.CampaignMovementAtTurnStart,
                MovementModeRules.ModesInEffect(unit.Command.ActedMovementModes, unit.Command.MovementMode, unit.BuildingStructureInstanceId != null)))
            .ToListAsync(cancelToken);

        return units
            .GroupBy(unit => unit.CommandId)
            .ToDictionary(group => group.Key, group => group.ToList());
    }

    /// <remarks>
    /// The step has paid for itself in memory but not yet saved, so a Unit the context is tracking is read for its points as they now stand. Reading the
    /// database alone would show the step's first move as taking no actions.
    /// </remarks>
    private static async Task<List<CandidateUnit>> GetForceUnitsAsync(AscendantEmpireContext context, int gameId, int commandId, CancellationToken cancelToken)
    {
        List<CandidateUnit> candidates = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == gameId && unit.CommandId == commandId)
            .Where(unit => unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => new CandidateUnit(
                unit.Id,
                unit.CommandId,
                unit.CampaignMapTileId,
                unit.HealthyCount,
                unit.InjuredCount,
                unit.UnitTemplateId,
                unit.CampaignMovementRemaining,
                unit.CampaignMovementAtTurnStart,
                MovementModeRules.ModesInEffect(unit.Command.ActedMovementModes, unit.Command.MovementMode, unit.BuildingStructureInstanceId != null)))
            .ToListAsync(cancelToken);

        return
        [
            .. candidates.Select(candidate => context.UnitInstances.Local.FirstOrDefault(tracked => tracked.Id == candidate.Id) is UnitInstance tracked
                ? candidate with { CampaignMovementRemaining = tracked.CampaignMovementRemaining }
                : candidate)
        ];
    }

    /// <summary>
    /// Visibility and conspicuousness for every template among the given Units, read once for a whole pass rather than once per Force.
    /// </summary>
    private async Task<TemplateTraits> GetTemplateTraitsAsync(AscendantEmpireContext context, IEnumerable<CandidateUnit> units, CancellationToken cancelToken)
    {
        int[] templateIds = [.. units.Select(unit => unit.UnitTemplateId).Distinct()];

        IReadOnlyDictionary<int, long> visibilityByTemplateId = await sightDataReader.GetTemplateVisibilityAsync(context, templateIds, cancelToken);

        HashSet<int> conspicuousTemplateIds =
        [
            .. await context.CompiledUnitTemplateCapabilities
                .AsNoTracking()
                .Where(capability => capability.TagCode == CapabilityTagCodes.CONSPICUOUS)
                .Where(capability => templateIds.Contains(capability.CompiledUnitTemplateId))
                .Select(capability => capability.CompiledUnitTemplateId)
                .ToListAsync(cancelToken)
        ];

        return new TemplateTraits(visibilityByTemplateId, conspicuousTemplateIds);
    }

    private static SpottingSubject BuildSubject(int commandId, List<CandidateUnit> units, SightTerrain terrain, TemplateTraits traits)
    {
        SpottingUnit[] spottingUnits =
        [
            .. units.Select(unit => new SpottingUnit(
                unit.HealthyTroops,
                unit.InjuredTroops,
                traits.VisibilityByTemplateId.GetValueOrDefault(unit.UnitTemplateId),
                traits.ConspicuousTemplateIds.Contains(unit.UnitTemplateId),
                ForceActivity.TookNoActions(unit.CampaignMovementRemaining, unit.CampaignMovementAtTurnStart)))
        ];

        MovementModes modes = units.Aggregate(MovementModes.None, (combined, unit) => combined | unit.MovementModes);

        return new SpottingSubject(commandId, terrain.BiomeType, terrain.GeographyType, spottingUnits, modes);
    }

    private static async Task<long> GetGameSeedAsync(AscendantEmpireContext context, int gameId, CancellationToken cancelToken)
    {
        return await context.GameIndex
            .AsNoTracking()
            .Where(game => game.Id == gameId)
            .Select(game => game.GenerationSeed)
            .SingleAsync(cancelToken);
    }

    private sealed record SpotStamp(int Round, int? PlayerTurnId, int TurnSequence);

    private sealed record TemplateTraits(IReadOnlyDictionary<int, long> VisibilityByTemplateId, IReadOnlySet<int> ConspicuousTemplateIds);

    private sealed record CandidateUnit(
        int Id,
        int CommandId,
        int CampaignMapTileId,
        int HealthyTroops,
        int InjuredTroops,
        int UnitTemplateId,
        long CampaignMovementRemaining,
        long CampaignMovementAtTurnStart,
        MovementModes MovementModes);
}
