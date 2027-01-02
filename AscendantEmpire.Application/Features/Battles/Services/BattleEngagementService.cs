using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Battles.Services;

/// <inheritdoc cref="IBattleEngagementService" />
internal sealed class BattleEngagementService(
    ILogger<BattleEngagementService> logger,
    IMediator mediator,
    IBattleLifecycleWriter battleLifecycleWriter,
    IPlayerBattleMapService playerBattleMapService,
    ICampaignOwnershipReader campaignOwnershipReader,
    ISpottedForceReader spottedForceReader,
    ICampaignTurnService campaignTurnService,
    IBattleRoundService battleRoundService) : IBattleEngagementService
{
    /// <inheritdoc />
    public async Task<ServiceResult<int>> CommenceAsync(AscendantEmpireContext context, BattleEngagement engagement, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(engagement);

        if (engagement.Attackers.Count == 0)
        {
            return ServiceResult<int>.Fail("A Battle cannot begin with nobody attacking.");
        }

        if (engagement.Defenders.Count == 0)
        {
            return ServiceResult<int>.Fail("A Battle cannot begin with nobody to fight.");
        }

        int attackerPlayerId = engagement.Attackers.First().PlayerId;

        if (engagement.Attackers.Any(attacker => attacker.PlayerId != attackerPlayerId))
        {
            return ServiceResult<int>.Fail("An attack is made by one Player's Forces.");
        }

        // Callers only ever hand over other Players' Forces, so this is a caller bug rather than something a player can do. Refused rather than trusted, because a Player on both sides would be
        // a duplicate on the roster, which the lifecycle writer would reject far less helpfully.
        if (engagement.Defenders.Any(defender => defender.PlayerId == attackerPlayerId))
        {
            return ServiceResult<int>.Fail("A Force cannot do battle with its own side.");
        }

        try
        {
            // The battle map first, before anything is placed or saved. The generator returns straight away when the tile already has one, which is what "subsequent battles reuse it" in
            // docs/design/battle-map/battle-maps.md asks for. It commits on its own connection, so a failure further down leaves a finished map behind - harmless, since the next Battle here reuses it.
            ServiceResult<int> battleMapResult = await mediator.Send(new GenerateBattleMapRequest(engagement.GameId, engagement.CampaignMapTileId), cancelToken);

            if (battleMapResult.HasSucceeded == false)
            {
                const string error = "The battlefield could not be prepared, so the battle cannot begin.";

                logger.LogWarning(
                    "{Error} Game Id: {GameId}, Campaign Map Tile Id: {CampaignMapTileId}. Errors: {Errors}",
                    error,
                    engagement.GameId,
                    engagement.CampaignMapTileId,
                    string.Join("; ", battleMapResult.Errors));

                return ServiceResult<int>.Fail(battleMapResult.Errors.Prepend(error));
            }

            int battleMapIndexId = battleMapResult.SuccessValue;

            bool isBattleMapComplete = await context.BattleMapIndex
                .AsNoTracking()
                .AnyAsync(index => index.Id == battleMapIndexId && index.GenerationStatus == MapCreationStatus.Complete, cancelToken);

            if (!isBattleMapComplete)
            {
                string error = $"Battle Map Index Id {battleMapIndexId} was reported as generated but is not complete, so nobody can fight on it.";
                logger.LogError("{Error} Game Id: {GameId}, Campaign Map Tile Id: {CampaignMapTileId}.", error, engagement.GameId, engagement.CampaignMapTileId);

                return ServiceResult<int>.Fail(error);
            }

            long gameSeed = await context.GameIndex
                .AsNoTracking()
                .Where(game => game.Id == engagement.GameId)
                .Select(game => game.GenerationSeed)
                .SingleAsync(cancelToken);

            // What the tile was when the fighting started, resolved off its ownership columns and its claims rather than read as a single column: there is none to read, because
            // claims are many-to-one and nothing is cached on the tile. See docs/design/campaign-map/tile-ownership.md.
            //
            // This Battle is not written yet, so it contributes nothing to the Disputed test: the status recorded is the one the tile had before this fighting began. A tile
            // already in battle cannot be stepped onto at all - StepForceHandler refuses it - so in practice that test only ever comes back false here.
            IReadOnlyDictionary<int, TileOwnership> ownershipByTileId = await campaignOwnershipReader.GetTileOwnershipAsync(
                context,
                engagement.GameId,
                [engagement.CampaignMapTileId],
                cancelToken);

            // The generator has already confirmed the tile exists, so a miss here would mean the map is incomplete rather than that the tile is unowned. Wilderness is still
            // the right reading of it: nobody holds a tile there is no row for.
            TileOwnership tileOwnership = ownershipByTileId.GetValueOrDefault(engagement.CampaignMapTileId) ?? TileOwnership.Unclaimed;

            // Ordered by id, so the same Forces on the same tile always produce the same roster, whatever order the caller found them in.
            List<UnitInstance> attackers = [.. engagement.Attackers.OrderBy(attacker => attacker.Id)];
            List<UnitInstance> defenders = [.. engagement.Defenders.OrderBy(defender => defender.Id)];

            // One side per Player. The attacker's Player goes first on the roster, then the defending Players in id order, so the history reads "attacker joined" before the defenders.
            int[] sidePlayerIds = [attackerPlayerId, .. defenders.Select(defender => defender.PlayerId).Distinct().Order()];

            IReadOnlySet<int> playerIdsWithSight = await GetPlayerIdsWithSightAsync(context, engagement.GameId, attackerPlayerId, attackers, defenders, cancelToken);

            Dictionary<int, string> factionNamesByPlayerId = await context.Players
                .AsNoTracking()
                .Where(player => sidePlayerIds.Contains(player.Id))
                .ToDictionaryAsync(player => player.Id, player => player.FactionName, cancelToken);

            Dictionary<int, BattleDeploymentArea> areasByUnitId = attackers.ToDictionary(
                attacker => attacker.Id,
                attacker => BattleDeploymentAreaRules.ForAttacker(
                    engagement.StepDirectionsByAttackerId[attacker.Id],
                    gameSeed,
                    engagement.CampaignMapTileId,
                    engagement.RoundNumber));

            BattleDeploymentArea defenderArea = BattleDeploymentAreaRules.ForDefenders(areasByUnitId.Values);

            foreach (UnitInstance defender in defenders)
            {
                areasByUnitId.Add(defender.Id, defenderArea);
            }

            Battle battle = BuildBattle(engagement, sidePlayerIds, factionNamesByPlayerId, tileOwnership, playerIdsWithSight);

            Dictionary<int, int?> groupNumbersByUnitId = BattleTileRules.GetStartingGroupNumbers(attackers.Concat(defenders));

            int[] commandIds = [.. attackers.Concat(defenders).Select(unit => unit.CommandId).Distinct()];
            Dictionary<int, MovementMode> modesByCommandId = await context.Commands
                .Where(command => commandIds.Contains(command.Id))
                .ToDictionaryAsync(command => command.Id, command => command.MovementMode, cancelToken);

            // Nobody is given a battle map tile: each Force waits to be deployed. Staged on the caller's tracked Forces and saved by the lifecycle writer below, with the Battle itself.
            // Their battle movement is left at none, because opening Round 1 below fills it.
            foreach (UnitInstance unit in attackers.Concat(defenders))
            {
                unit.Battle = battle;
                unit.DeploymentArea = areasByUnitId[unit.Id];

                context.BattleUnits.Add(new BattleUnit
                {
                    Battle = battle,
                    UnitInstanceId = unit.Id,
                    BattleGroupNumber = groupNumbersByUnitId[unit.Id],
                    Size = unit.InitialStrength,
                    HealthyCount = unit.HealthyCount,
                    InjuredCount = unit.InjuredCount,
                    MovementMode = MovementModeRules.CurrentMode(modesByCommandId[unit.CommandId], isBuilding: unit.BuildingStructureInstanceId is not null)
                });
            }

            // One transaction for every write from here on. It is opened only now, after the battle map exists, because the generator holds an exclusive lock on battle.BattleMap inside its own
            // transaction on another connection, and the Player Battle Map writes below read from that table. A caller already inside a transaction keeps ownership of it; otherwise this one is
            // ours, and disposing it uncommitted - on any refusal or exception below - rolls every write back.
            await using IDbContextTransaction? ownTransaction = context.Database.CurrentTransaction is null ? await context.Database.BeginTransactionAsync(cancelToken) : null;

            // Every side's view of the battle map, unexplored. These rows are written straight to the database rather than staged, so they go in before the Battle is recorded, and roll back
            // with it if it cannot be.
            ServiceResult<int> initialiseResult = await playerBattleMapService.InitialiseAsync(context, engagement.GameId, battleMapIndexId, sidePlayerIds, cancelToken);

            if (initialiseResult.HasSucceeded == false)
            {
                const string error = "The players' views of the battlefield could not be prepared, so the battle cannot begin.";

                logger.LogWarning(
                    "{Error} Game Id: {GameId}, Campaign Map Tile Id: {CampaignMapTileId}. Errors: {Errors}",
                    error,
                    engagement.GameId,
                    engagement.CampaignMapTileId,
                    string.Join("; ", initialiseResult.Errors));

                return ServiceResult<int>.Fail(initialiseResult.Errors.Prepend(error));
            }

            // The writer's first save flushes everything the caller has staged on this context - the attacker's move and its Moved history row, the movement points it paid, and the deployment
            // areas above - and it joins the transaction above rather than opening its own. That documented behaviour is what makes the whole step one commit: the move is never saved without
            // the Battle, nor the Battle without the move.
            ServiceResultBase commenceResult = await battleLifecycleWriter.CommenceAsync(context, battle, engagement.PlayerTurnId, cancelToken);

            if (commenceResult.HasSucceeded == false)
            {
                const string error = "The battle could not be recorded, so it has not begun.";

                logger.LogWarning(
                    "{Error} Game Id: {GameId}, Campaign Map Tile Id: {CampaignMapTileId}. Errors: {Errors}",
                    error,
                    engagement.GameId,
                    engagement.CampaignMapTileId,
                    string.Join("; ", commenceResult.Errors));

                return ServiceResult<int>.Fail(commenceResult.Errors.Prepend(error));
            }

            // Allies, ambushes and sharing vision come later: see "Vision: later plans" in docs/design/battle-map/battle-maps.md.
            // Still inside the one transaction, so a reveal that fails takes the Battle with it.
            if (tileOwnership.OwnedByPlayerId is int ownerPlayerId && sidePlayerIds.Contains(ownerPlayerId))
            {
                ServiceResult<int> visionResult = await ExploreForOwnerAsync(context, engagement.GameId, battleMapIndexId, ownerPlayerId, cancelToken);

                if (visionResult.HasSucceeded == false)
                {
                    const string error = "The battlefield could not be revealed to the tile's owner, so the battle has not begun.";

                    logger.LogWarning(
                        "{Error} Game Id: {GameId}, Campaign Map Tile Id: {CampaignMapTileId}, Owner Player Id: {OwnerPlayerId}. Errors: {Errors}",
                        error,
                        engagement.GameId,
                        engagement.CampaignMapTileId,
                        ownerPlayerId,
                        string.Join("; ", visionResult.Errors));

                    return ServiceResult<int>.Fail(visionResult.Errors.Prepend(error));
                }
            }

            // The attacker takes battle Round 1 during the campaign Turn they attacked in; the lane was built on Round 1 with them first.
            int battleTurnQueueId = await context.TurnQueues.Where(queue => queue.BattleId == battle.Id).Select(queue => queue.Id).SingleAsync(cancelToken);
            ServiceResultBase firstRoundResult = await battleRoundService.StartRoundAsync(context, battleTurnQueueId, roundNumber: 1, cancelToken);

            if (firstRoundResult.HasSucceeded == false)
            {
                const string error = "The battle's first Round could not be opened, so the battle has not begun.";

                logger.LogWarning("{Error} Battle Id: {BattleId}. Errors: {Errors}", error, battle.Id, string.Join("; ", firstRoundResult.Errors));

                return ServiceResult<int>.Fail(firstRoundResult.Errors.Prepend(error));
            }

            if (ownTransaction is not null)
            {
                await ownTransaction.CommitAsync(cancelToken);
            }

            logger.LogInformation(
                "Battle Id {BattleId} commenced on Campaign Map Tile Id {CampaignMapTileId} in Game Id {GameId}: Unit Instance Id(s) {AttackerIds} of Player Id {AttackerPlayerId} attacked {DefenderCount} Force(s) of Player Id(s) {DefendingPlayerIds}. Sides with sight: {PlayerIdsWithSight}.",
                battle.Id,
                engagement.CampaignMapTileId,
                engagement.GameId,
                string.Join(", ", attackers.Select(attacker => attacker.Id)),
                attackerPlayerId,
                defenders.Count,
                string.Join(", ", sidePlayerIds.Skip(1)),
                string.Join(", ", playerIdsWithSight.Order()));

            return ServiceResult<int>.Succeed(battle.Id);
        }
        catch (Exception ex)
        {
            const string error = "An error occurred while starting a battle.";

            logger.LogError(
                ex,
                "{Error} Game Id: {GameId}, Campaign Map Tile Id: {CampaignMapTileId}, Attacker Player Id: {AttackerPlayerId}.",
                error,
                engagement.GameId,
                engagement.CampaignMapTileId,
                attackerPlayerId);

            return ServiceResult<int>.Fail(error);
        }
    }

    /// <summary>
    /// Explores the whole battle map for the owner of its tile, who knows their own ground.
    /// </summary>
    /// <remarks>
    /// Stamped with the owner's own Turn, as their later reads will be. The attacker's could be newer, and "last seen" would then go backwards.
    /// </remarks>
    private async Task<ServiceResult<int>> ExploreForOwnerAsync(AscendantEmpireContext context, int gameId, int battleMapIndexId, int ownerPlayerId, CancellationToken cancelToken)
    {
        ServiceResult<int> turnResult = await campaignTurnService.GetObservationTurnIdAsync(context, gameId, ownerPlayerId, cancelToken);

        if (turnResult.HasSucceeded == false)
        {
            return turnResult;
        }

        return await playerBattleMapService.GrantFullVisionAsync(context, battleMapIndexId, ownerPlayerId, turnResult.SuccessValue, cancelToken);
    }

    /// <summary>
    /// Builds the new, unsaved Battle and its founding roster.
    /// </summary>
    /// <param name="sidePlayerIds">One entry per side, attacker first.</param>
    /// <param name="tileOwnership">What the tile was when the fighting started.</param>
    /// <param name="playerIdsWithSight">The sides that had spotted the enemy when the Battle began.</param>
    private static Battle BuildBattle(
        BattleEngagement engagement,
        int[] sidePlayerIds,
        Dictionary<int, string> factionNamesByPlayerId,
        TileOwnership tileOwnership,
        IReadOnlySet<int> playerIdsWithSight)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        return new Battle
        {
            GameId = engagement.GameId,
            CampaignMapTileId = engagement.CampaignMapTileId,
            GlobalBattleName = BuildBattleName(engagement.RoundNumber, sidePlayerIds, factionNamesByPlayerId),
            CommencedAtRoundNumber = engagement.RoundNumber,

            OriginalTileStatus = tileOwnership.Status,

            // The effective holder rather than the owner: an occupier is drawing from the tile without owning it, and it is the side actually holding the ground that a
            // battle over it is being fought against. Nothing writes the occupier column yet, so today this resolves to the owner either way.
            OriginalTileOwnerId = tileOwnership.EffectiveHolderPlayerId,

            ConcludedAtRoundNumber = null,
            VictorId = null,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = [],
            BattleParticipants =
            [
                .. sidePlayerIds.Select(playerId => new BattleParticipant
                {
                    PlayerId = playerId,
                    JoinedAtRoundNumber = engagement.RoundNumber,
                    IsStillInBattle = true,
                    LeftAtRoundNumber = null,
                    ExitReason = BattleExitReason.NotApplicable,
                    PlayerBattleName = null,
                    HadSightAtCommencement = playerIdsWithSight.Contains(playerId),
                    RowVersion = []
                })
            ]
        };
    }

    /// <summary>
    /// The sides that had spotted at least one Force of the enemy when the Battle began: for the attacker, any defender; for a defending Player, any attacker.
    /// </summary>
    /// <remarks>
    /// Spotted rows still staged on the context count too, so a Force spotted by the very step that starts the Battle was seen before it began. A Unit in a Command is spotted through it.
    /// </remarks>
    private async Task<IReadOnlySet<int>> GetPlayerIdsWithSightAsync(
        AscendantEmpireContext context,
        int gameId,
        int attackerPlayerId,
        IReadOnlyCollection<UnitInstance> attackers,
        IReadOnlyCollection<UnitInstance> defenders,
        CancellationToken cancelToken)
    {
        HashSet<int> attackingCommandIds = [.. attackers.Select(attacker => attacker.CommandId)];
        HashSet<int> defendingCommandIds = [.. defenders.Select(defender => defender.CommandId)];
        int[] sidePlayerIds = [attackerPlayerId, .. defenders.Select(defender => defender.PlayerId).Distinct()];

        IReadOnlyCollection<PlayerSpottedForce> savedRows = await spottedForceReader.GetSpottedRowsAsync(
            context,
            gameId,
            playerIds: sidePlayerIds,
            commandIds: [.. attackingCommandIds, .. defendingCommandIds],
            cancelToken);

        IEnumerable<PlayerSpottedForce> stagedRows = context.PlayerSpottedForces.Local.Where(row => row.GameId == gameId);

        HashSet<int> playerIdsWithSight = [];

        foreach (PlayerSpottedForce row in savedRows.Concat(stagedRows))
        {
            HashSet<int> enemyCommandIds = row.PlayerId == attackerPlayerId ? defendingCommandIds : attackingCommandIds;

            if (sidePlayerIds.Contains(row.PlayerId) && enemyCommandIds.Contains(row.CommandId))
            {
                playerIdsWithSight.Add(row.PlayerId);
            }
        }

        return playerIdsWithSight;
    }

    /// <summary>
    /// A default name for the Battle, such as "Battle 4 between Rome and Carthage".
    /// </summary>
    /// <remarks>
    /// Cut to the column's length rather than refused, since a long list of faction names is no reason not to fight.
    /// </remarks>
    private static string BuildBattleName(int roundNumber, int[] sidePlayerIds, Dictionary<int, string> factionNamesByPlayerId)
    {
        IEnumerable<string> sideNames = sidePlayerIds.Select(playerId => factionNamesByPlayerId.TryGetValue(playerId, out string? factionName) ? factionName : $"Player #{playerId}");

        string name = $"Battle {roundNumber} between {string.Join(" and ", sideNames)}";

        return name.Length <= Battle.BATTLE_NAME_LENGTH ? name : name[..Battle.BATTLE_NAME_LENGTH];
    }
}
