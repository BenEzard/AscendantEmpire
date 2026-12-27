using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Intelligence.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Intelligence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Intelligence.Services;

/// <inheritdoc cref="IForceSightingFoldService" />
internal class ForceSightingFoldService(
    ILogger<ForceSightingFoldService> logger,
    ISightDataReader sightDataReader,
    IWitnessService witnessService,
    ISpottedForceReader spottedForceReader) : IForceSightingFoldService
{
    /// <inheritdoc />
    public async Task<ServiceResultBase> FoldTurnAsync(AscendantEmpireContext context, int gameId, int playerTurnId, int actingPlayerId, CancellationToken cancelToken = default)
    {
        try
        {
            // The Turn's whole movement feed. Only this Turn's rows are ever needed: a Moved row carries the tile it stepped off, which is what gives a Force its origin step.
            List<MovementHistory> rows = await context.MovementHistory
                .AsNoTracking()
                .Where(row => row.GameId == gameId && row.PlayerTurnId == playerTurnId)
                .ToListAsync(cancelToken);

            if (rows.Count == 0)
            {
                // Nothing moved, appeared or died, so nobody saw anything. There can be no reports from an earlier run to replace either, since those would have needed rows.
                logger.LogDebug("No movement history for Player Turn Id {PlayerTurnId} in Game Id {GameId}, so there are no sightings to raise.", playerTurnId, gameId);
                return ServiceResultBase.Succeed();
            }

            CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, gameId, cancelToken);

            if (geometry is null)
            {
                string error = $"Game Id {gameId} was not found while raising sighting reports.";
                logger.LogWarning("{Error}", error);
                return ServiceResultBase.NotFound(error);
            }

            IReadOnlyList<ForcePath> paths = ForcePath.BuildAll(rows, geometry);

            // Strength as it stands now, for the Forces still alive. A Force destroyed during the Turn has no row left, and its sightings carry no strength.
            int[] unitInstanceIds = [.. paths.Select(path => path.UnitInstanceId)];

            var livingForces = await context.UnitInstances
                .AsNoTracking()
                .Where(force => unitInstanceIds.Contains(force.Id))
                .Select(force => new { force.Id, force.HealthyCount, force.CommandId })
                .ToListAsync(cancelToken);

            Dictionary<int, int> healthyTroopsByUnitInstanceId = livingForces.ToDictionary(force => force.Id, force => force.HealthyCount);
            Dictionary<int, int?> commandIdByUnitInstanceId = rows.GroupBy(row => row.UnitInstanceId).ToDictionary(group => group.Key, group => group.MaxBy(row => row.TurnSequence)!.CommandId);

            // A deleted Force keeps the Command its last row names.
            foreach (var force in livingForces)
            {
                commandIdByUnitInstanceId[force.Id] = force.CommandId;
            }

            Dictionary<int, ForceKey> forceKeyByUnitInstanceId = unitInstanceIds.Distinct().ToDictionary(id => id, id => ForceKey.Of(id, commandIdByUnitInstanceId[id]));

            int roundNumber = await context.PlayerTurns
                .Where(turn => turn.Id == playerTurnId)
                .Select(turn => turn.RoundNumber)
                .SingleAsync(cancelToken);

            List<PlayerReport> reports = [];
            List<PlayerKnownForce> knownForceSightings = [];
            Dictionary<int, IReadOnlyList<int>> forgettingPlayerIdsByUnitInstanceId = [];

            // One witness query per owner. A Force's owner is never told they were seen by themselves, so each owner's coalition is excluded along with the acting Player's. Today every row in a
            // Turn belongs to the acting Player and this is one query; it becomes several once combat can destroy another Player's Forces during someone else's Turn.
            foreach (IGrouping<int, ForcePath> ownerPaths in paths.GroupBy(path => path.OwnerPlayerId).OrderBy(group => group.Key))
            {
                var query = new WitnessQuery
                {
                    GameId = gameId,
                    PlayerTurnId = playerTurnId,
                    ExcludedPlayerIds = [.. new[] { actingPlayerId, ownerPaths.Key }.Distinct()],
                    Probes =
                    [
                        .. ownerPaths.SelectMany(path => path.Steps.Select(step => new WitnessProbe
                        {
                            Key = step.ProbeKey,
                            Location = step.Location,
                            TurnSequence = step.TurnSequence,
                            Force = new ForceSubject
                            {
                                UnitInstanceId = path.UnitInstanceId,
                                UnitTemplateId = path.UnitTemplateId,
                                HealthyTroops = HealthyTroopsOf(path, healthyTroopsByUnitInstanceId)
                            }
                        }))
                    ]
                };

                ServiceResult<IReadOnlyDictionary<long, IReadOnlyCollection<WitnessingCoalition>>> witnessResult = await witnessService.FindWitnessesAsync(context, query, cancelToken);

                if (witnessResult.HasSucceeded == false || witnessResult.SuccessValue is null)
                {
                    string error = $"Could not work out who watched Player Id {ownerPaths.Key}'s Forces during Player Turn Id {playerTurnId}.";
                    logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", witnessResult.Errors));
                    return ServiceResultBase.Fail(witnessResult.Errors.Prepend(error));
                }

                IReadOnlyDictionary<long, IReadOnlyCollection<WitnessingCoalition>> spottedWitnesses = await KeepSpottingWitnessesAsync(
                    context,
                    gameId,
                    playerTurnId,
                    roundNumber,
                    [.. ownerPaths],
                    forceKeyByUnitInstanceId,
                    witnessResult.SuccessValue,
                    cancelToken);

                foreach (ForcePath path in ownerPaths)
                {
                    IReadOnlyList<CoalitionForceTracks> coalitionTracks = ForceTrackFolder.Fold(path, spottedWitnesses, geometry);
                    int? healthyTroops = HealthyTroopsOf(path, healthyTroopsByUnitInstanceId);

                    reports.AddRange(SightingRecordBuilder.BuildReports(gameId, playerTurnId, path, coalitionTracks, healthyTroops));
                    knownForceSightings.AddRange(SightingRecordBuilder.BuildKnownForces(gameId, playerTurnId, path, coalitionTracks, healthyTroops));

                    IReadOnlyList<int> forgettingPlayerIds = SightingRecordBuilder.BuildForgottenForces(coalitionTracks);

                    if (forgettingPlayerIds.Count > 0)
                    {
                        forgettingPlayerIdsByUnitInstanceId[path.UnitInstanceId] = forgettingPlayerIds;
                    }
                }
            }

            await SaveAsync(context, gameId, playerTurnId, reports, knownForceSightings, forgettingPlayerIdsByUnitInstanceId, cancelToken);

            logger.LogInformation(
                "Raised {ReportCount} sighting report(s) and refreshed {KnownForceCount} known Force(s) from {ForceCount} Force(s) in Player Turn Id {PlayerTurnId}, Game Id {GameId}.",
                reports.Count,
                knownForceSightings.Count,
                paths.Count,
                playerTurnId,
                gameId);

            return ServiceResultBase.Succeed();
        }
        catch (Exception ex)
        {
            string error = $"An error occurred while raising sighting reports for Player Turn Id {playerTurnId} in Game Id {gameId}.";
            logger.LogError(ex, "{Error}", error);

            return ServiceResultBase.Fail(error);
        }
    }

    /// <summary>
    /// Narrows each probe's witnesses to the coalitions that had spotted the Force by that step.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Being in view is not enough to be reported, just as it is not enough to be shown on the map: a coalition hears of a step only if one of its members had spotted the Force by then. See
    /// "Spotting" in <c>docs/design/campaign-map/vision.md</c>.
    /// </para>
    /// <para>
    /// A Force deleted earlier in end-of-Turn processing keeps its spotted rows, which have no foreign key to it, so those who had spotted it still hear of it.
    /// </para>
    /// </remarks>
    private async Task<IReadOnlyDictionary<long, IReadOnlyCollection<WitnessingCoalition>>> KeepSpottingWitnessesAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerTurnId,
        int roundNumber,
        IReadOnlyCollection<ForcePath> paths,
        Dictionary<int, ForceKey> forceKeyByUnitInstanceId,
        IReadOnlyDictionary<long, IReadOnlyCollection<WitnessingCoalition>> witnessesByProbeKey,
        CancellationToken cancelToken)
    {
        int[] witnessingPlayerIds = [.. witnessesByProbeKey.Values.SelectMany(coalitions => coalitions).SelectMany(coalition => coalition.MemberPlayerIds).Distinct()];
        ForceKey[] forces = [.. paths.Select(path => forceKeyByUnitInstanceId[path.UnitInstanceId]).Distinct()];

        IReadOnlyCollection<PlayerSpottedForce> rows = witnessingPlayerIds.Length == 0 || forces.Length == 0
            ? []
            : await spottedForceReader.GetSpottedRowsAsync(context, gameId, witnessingPlayerIds, forces, cancelToken);

        ILookup<(int PlayerId, ForceKey Force), PlayerSpottedForce> rowsBySpotter = rows.ToLookup(row => (row.PlayerId, SpottedForceReader.KeyOf(row)));

        // Every probe keeps its key, if only with nobody, since the fold looks each step up.
        Dictionary<long, IReadOnlyCollection<WitnessingCoalition>> kept = witnessesByProbeKey.Keys.ToDictionary(probeKey => probeKey, _ => (IReadOnlyCollection<WitnessingCoalition>)[]);

        foreach (ForcePath path in paths)
        {
            ForceKey force = forceKeyByUnitInstanceId[path.UnitInstanceId];

            foreach (ForceStep step in path.Steps)
            {
                if (witnessesByProbeKey.TryGetValue(step.ProbeKey, out IReadOnlyCollection<WitnessingCoalition>? coalitions) == false)
                {
                    continue;
                }

                kept[step.ProbeKey] =
                [
                    .. coalitions.Where(coalition => coalition.MemberPlayerIds.Any(playerId =>
                        rowsBySpotter[(playerId, force)].Any(row => WasSpottedBy(row, roundNumber, playerTurnId, step.TurnSequence))))
                ];
            }
        }

        return kept;
    }

    /// <summary>
    /// Whether a spotted row was in place by the given step of this Turn.
    /// </summary>
    /// <remarks>
    /// Turns of one Round run in id order, so a lower Turn id in the same Round is an earlier Turn. A row with no Turn was written by the start-of-Round pass, before anybody moved.
    /// </remarks>
    private static bool WasSpottedBy(PlayerSpottedForce row, int roundNumber, int playerTurnId, int turnSequence)
    {
        if (row.SpottedAtRound != roundNumber)
        {
            return row.SpottedAtRound < roundNumber;
        }

        if (row.SpottedOnPlayerTurnId is not int spottedOnPlayerTurnId)
        {
            return true;
        }

        return spottedOnPlayerTurnId == playerTurnId ? row.SpottedAtTurnSequence <= turnSequence : spottedOnPlayerTurnId < playerTurnId;
    }

    private static int? HealthyTroopsOf(ForcePath path, Dictionary<int, int> healthyTroopsByUnitInstanceId)
    {
        return healthyTroopsByUnitInstanceId.TryGetValue(path.UnitInstanceId, out int healthyTroops) ? healthyTroops : null;
    }

    /// <summary>
    /// Replaces the Turn's Force reports and upserts the known Forces, in one transaction.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Replacing rather than appending is what makes a re-run safe: the Turn's reports are deleted and raised again from the same history, which gives the same answer.
    /// </para>
    /// <para>
    /// Known Forces are only overwritten by a sighting at least as recent as the one they hold, so a re-run of an older Turn can never roll a Player's memory backwards.
    /// </para>
    /// </remarks>
    private static async Task SaveAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerTurnId,
        List<PlayerReport> reports,
        List<PlayerKnownForce> knownForceSightings,
        Dictionary<int, IReadOnlyList<int>> forgettingPlayerIdsByUnitInstanceId,
        CancellationToken cancelToken)
    {
        await using IDbContextTransaction? ownTransaction = context.Database.CurrentTransaction is null ? await context.Database.BeginTransactionAsync(cancelToken) : null;

        // Path tiles first: they hold the foreign key to the reports, which is NoAction.
        await context.PlayerReportPathTiles
            .Where(tile => context.PlayerReports.Any(report => report.Id == tile.PlayerReportId
                && report.RaisedDuringPlayerTurnId == playerTurnId
                && report.ReportType == PlayerReportType.ForceSighted))
            .ExecuteDeleteAsync(cancelToken);

        await context.PlayerReports
            .Where(report => report.RaisedDuringPlayerTurnId == playerTurnId && report.ReportType == PlayerReportType.ForceSighted)
            .ExecuteDeleteAsync(cancelToken);

        // Each report brings its path tiles with it, through the navigation, so they are inserted once the report has its id.
        context.PlayerReports.AddRange(reports);

        // No recency check: an absorbed Force no longer exists, so no later sighting of it can be lost.
        foreach ((int unitInstanceId, IReadOnlyList<int> forgettingPlayerIds) in forgettingPlayerIdsByUnitInstanceId)
        {
            await context.PlayerKnownForces
                .Where(known => known.GameId == gameId && known.UnitInstanceId == unitInstanceId && forgettingPlayerIds.Contains(known.PlayerId))
                .ExecuteDeleteAsync(cancelToken);
        }

        if (knownForceSightings.Count > 0)
        {
            int[] knowingPlayerIds = [.. knownForceSightings.Select(sighting => sighting.PlayerId).Distinct()];
            int[] knownUnitInstanceIds = [.. knownForceSightings.Select(sighting => sighting.UnitInstanceId).Distinct()];

            // Tracked, because the ones a sighting supersedes are updated in place. The query can over-fetch a little - every pairing of those Players and Forces - which is harmless.
            Dictionary<(int PlayerId, int UnitInstanceId), PlayerKnownForce> existingByKey = await context.PlayerKnownForces
                .Where(known => known.GameId == gameId && knowingPlayerIds.Contains(known.PlayerId) && knownUnitInstanceIds.Contains(known.UnitInstanceId))
                .ToDictionaryAsync(known => (known.PlayerId, known.UnitInstanceId), cancelToken);

            foreach (PlayerKnownForce sighting in knownForceSightings)
            {
                if (existingByKey.TryGetValue((sighting.PlayerId, sighting.UnitInstanceId), out PlayerKnownForce? existing) == false)
                {
                    context.PlayerKnownForces.Add(sighting);
                    existingByKey[(sighting.PlayerId, sighting.UnitInstanceId)] = sighting;

                    continue;
                }

                if (SightingRecordBuilder.Supersedes(sighting, existing))
                {
                    SightingRecordBuilder.CopySighting(from: sighting, to: existing);
                }
            }
        }

        await context.SaveChangesAsync(cancelToken);

        if (ownTransaction is not null)
        {
            await ownTransaction.CommitAsync(cancelToken);
        }
    }
}
