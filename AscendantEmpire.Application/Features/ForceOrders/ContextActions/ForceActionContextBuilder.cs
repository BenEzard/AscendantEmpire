using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Features.Military;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions;

/// <inheritdoc cref="IForceActionContextBuilder"/>
internal sealed class ForceActionContextBuilder(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ITakeableMapResourceReader takeableMapResourceReader,
    IForceCarryingCapacityReader forceCarryingCapacityReader,
    ITileAssetReader tileAssetReader,
    ISpottedForceReader spottedForceReader,
    IPlayerRelationshipReader relationshipReader,
    IContactReachReader contactReachReader,
    IMediator mediator) : IForceActionContextBuilder
{
    public async Task<IReadOnlyCollection<ForceActionContext>?> BuildAsync(
        int gameId,
        int playerId,
        IReadOnlyCollection<int> forceIds,
        CancellationToken cancelToken)
    {
        ArgumentNullException.ThrowIfNull(forceIds);

        // The same Force listed twice is one Force. Deduplicating here rather than trusting the caller is what keeps the count check below honest:
        // with duplicates left in, a selection of [7, 7] would compare one projected row against two requested ids and be rejected as incomplete.
        List<int> requestedForceIds = [.. forceIds.Distinct()];

        if (requestedForceIds.Count == 0)
        {
            return null;
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // The selected Forces are fetched on their own rather than as part of the tile query, so that "no such Force" and "the Force is there but
        // it isn't yours" can be told apart from "the tile is empty" by the caller.
        List<ForceActionForce> selectedForces = await ProjectForces(context)
            .Where(force => requestedForceIds.Contains(force.UnitInstanceId))
            .ToListAsync(cancelToken);

        // All-or-nothing: a selection is answerable only if every Force in it exists, is still standing and belongs to the caller. A short count
        // covers "no such id", "in another game" and "wiped out" together, exactly as the single-Force build always did.
        if (selectedForces.Count != requestedForceIds.Count || selectedForces.Exists(force => force.PlayerId != playerId))
        {
            return null;
        }

        selectedForces = await HideUnmetTileOwnersAsync(context, gameId, playerId, selectedForces, cancelToken);

        // Every tile the selection stands on. The selection bar can only offer Forces from one tile today, so this is virtually always a single id —
        // but grouping by tile costs nothing here and means a cross-tile selection would need no change to this builder.
        List<int> occupiedTileIds = [.. selectedForces.Select(force => force.CampaignMapTileId).Distinct()];

        // Only the player's own Forces are gathered; a spotted enemy reaches the context as a flag.
        List<ForceActionForce> forcesOnOccupiedTiles = await ProjectForces(context)
            .Where(force => occupiedTileIds.Contains(force.CampaignMapTileId))
            .Where(force => force.PlayerId == playerId)
            .ToListAsync(cancelToken);

        HashSet<int> selectedCommandIds = [.. selectedForces.Select(force => force.CommandId)];
        IReadOnlyDictionary<int, IReadOnlyCollection<int>> tierSizesByTagId = await ReadTierSizesAsync(
            playerId,
            forcesOnOccupiedTiles.Where(force => selectedCommandIds.Contains(force.CommandId)),
            cancelToken);

        selectedForces = selectedForces.ConvertAll(force => WithTierSizes(force, tierSizesByTagId));
        forcesOnOccupiedTiles = forcesOnOccupiedTiles.ConvertAll(force => selectedCommandIds.Contains(force.CommandId) ? WithTierSizes(force, tierSizesByTagId) : force);

        ILookup<int, ForceActionOfficer> officersByCommandId = (await CommandOfficerReader.ReadAsync(context, playerId, selectedCommandIds, cancelToken))
            .ToLookup(officer => officer.CommandId, officer => new ForceActionOfficer(IsCommander: officer.SuperiorOfficerId is null, officer.MaxSoldiers));

        // What each occupied tile holds that this player could take from, judged by the one reader the options endpoint and the write path also go
        // through — so a resource the button offers is a resource the order can actually take.
        IReadOnlyDictionary<int, IReadOnlyCollection<TakeableMapResource>> takeableByTileId =
            await takeableMapResourceReader.GetForTilesAsync(context, gameId, playerId, occupiedTileIds, cancelToken);

        IReadOnlyDictionary<int, IReadOnlyCollection<TileAssetPile>> pilesByTileId =
            await tileAssetReader.GetForTilesAsync(context, gameId, occupiedTileIds, cancelToken);

        // What each of them can still carry. A per-Force aggregate over its hold priced through the Asset catalogue cannot be derived from anything the
        // queries above return, so it is read on its own - scalars only, which is what keeps this builder off the heavier test tier.
        IReadOnlyDictionary<int, ForceCarryingCapacity> capacityByForceId = await forceCarryingCapacityReader.GetForForcesAsync(
            context,
            [.. forcesOnOccupiedTiles.Select(force => force.UnitInstanceId)],
            cancelToken);

        IReadOnlySet<int> tileIdsWithSpottedEnemy = await GetTileIdsWithSpottedEnemyAsync(context, gameId, playerId, occupiedTileIds, cancelToken);

        List<int> tileIdsWithBattle = await context.Battles
            .AsNoTracking()
            .Where(battle => battle.GameId == gameId && occupiedTileIds.Contains(battle.CampaignMapTileId) && battle.ConcludedAtRoundNumber == null)
            .Select(battle => battle.CampaignMapTileId)
            .ToListAsync(cancelToken);

        IReadOnlyDictionary<int, IReadOnlySet<int>> unmetPlayersInReachByTileId =
            await contactReachReader.GetPlayersInReachAsync(context, gameId, playerId, occupiedTileIds, cancelToken);

        // The queries above grow only with the distinct commissioned organisations selected, never with how many Forces are selected or how many action types exist.
        Dictionary<int, List<ForceActionForce>> forcesByTileId = forcesOnOccupiedTiles
            .Select(force => WithCarrying(force, capacityByForceId))
            .GroupBy(force => force.CampaignMapTileId)
            .ToDictionary(tile => tile.Key, tile => tile.ToList());

        // Ordered by Force id so the reasons an action comes back unavailable arrive in a stable order, however the caller happened to list the ids.
        // Without it, two requests selecting the same Forces could reshuffle the reasons in the tooltip.
        return
        [
            .. selectedForces
                .OrderBy(force => force.UnitInstanceId)
                .Select(force => WithCarrying(force, capacityByForceId))
                .Select(force =>
                {
                    ForceActionForce[] otherForcesOnTile = forcesByTileId.TryGetValue(force.CampaignMapTileId, out List<ForceActionForce>? tileMates)
                        ? [.. tileMates.Where(other => other.UnitInstanceId != force.UnitInstanceId)]
                        : [];

                    return new ForceActionContext
                    {
                        SelectedForce = force,
                        OtherForcesOnTile = otherForcesOnTile,
                        OtherSelectedForcesOnTile = [.. otherForcesOnTile.Where(other => requestedForceIds.Contains(other.UnitInstanceId))],
                        TakeableMapResourcesOnTile = takeableByTileId.TryGetValue(force.CampaignMapTileId, out IReadOnlyCollection<TakeableMapResource>? takeable)
                            ? takeable
                            : [],
                        TileAssetsOnTile = pilesByTileId.TryGetValue(force.CampaignMapTileId, out IReadOnlyCollection<TileAssetPile>? piles) ? piles : [],
                        HasSpottedEnemyOnTile = tileIdsWithSpottedEnemy.Contains(force.CampaignMapTileId),
                        IsBattleUnderWayOnTile = tileIdsWithBattle.Contains(force.CampaignMapTileId),
                        CanMakeContact = unmetPlayersInReachByTileId.ContainsKey(force.CampaignMapTileId),
                        CommandOfficers = [.. officersByCommandId[force.CommandId]]
                    };
                })
        ];

        // A Force the capacity read could not price carries nothing and can take nothing on, which is the honest answer for a Force whose template has no
        // compiled snapshot - the state that leaves it out of that read in the first place.
        static ForceActionForce WithCarrying(ForceActionForce force, IReadOnlyDictionary<int, ForceCarryingCapacity> capacityByForceId)
        {
            ForceCarryingCapacity carrying = capacityByForceId.TryGetValue(force.UnitInstanceId, out ForceCarryingCapacity? priced)
                ? priced
                : ForceCarryingCapacity.None;

            return force with
            {
                CarryingCapacityRaw = carrying.CapacityRaw,
                CarryingCapacityPerIndividualRaw = carrying.PerIndividualRaw,
                CarriedWeightRaw = carrying.CarriedWeightRaw
            };
        }

        // Shared projection so the selected Forces and their neighbours are always shaped identically.
        // Everything the strategies read is flattened off the compiled snapshot here, so no EF entity escapes into the pure rule layer.
        IQueryable<ForceActionForce> ProjectForces(AscendantEmpireContext dbContext)
        {
            return dbContext.UnitInstances
                .AsNoTracking()
                .Where(force => force.GameId == gameId)
                .Where(force => force.HealthyCount + force.InjuredCount > 0) // A wiped-out force has no actions to offer.
                .Select(force => new ForceActionForce
                {
                    UnitInstanceId = force.Id,
                    PlayerId = force.PlayerId,
                    CampaignMapTileId = force.CampaignMapTileId,
                    CommandId = force.CommandId,
                    InitialStrength = force.InitialStrength,
                    // The compiled snapshot always exists: a Force cannot be spawned from an uncompiled template.
                    DisplayName = force.Name ?? force.UnitTemplate.Compiled!.DisplayName,
                    HealthyCount = force.HealthyCount,
                    InjuredCount = force.InjuredCount,
                    CampaignMovementRemaining = force.CampaignMovementRemaining,
                    CampaignMovementPoints = force.UnitTemplate.Compiled!.CampaignMovementPoints,
                    Organisation = force.UnitTemplate.Compiled!.OrganisationTag == null
                        ? null
                        : new ForceActionOrganisation
                        {
                            TagId = force.UnitTemplate.Compiled!.OrganisationTag!.Id,
                            Code = force.UnitTemplate.Compiled!.OrganisationTag!.Code,
                            DisplayName = force.UnitTemplate.Compiled!.OrganisationTag!.DisplayName,
                            LeadershipModel = force.UnitTemplate.Compiled!.OrganisationTag!.LeadershipModel,
                            UnledBaseSize = force.UnitTemplate.Compiled!.OrganisationTag!.UnledBaseSize,
                            UnledMaxSize = force.UnitTemplate.Compiled!.OrganisationTag!.UnledMaxSize
                        },
                    // Flattened to a list of codes rather than the capability rows themselves, for the same reason the organisation tag is
                    // flattened: the rule layer asks "does this Force carry X", and nothing about the snapshot row helps it answer that.
                    CapabilityTagCodes = force.UnitTemplate.Compiled!.Capabilities.Select(capability => capability.TagCode).ToList(),
                    // The tile the Force is standing on. Two scalars rather than the tile itself, which keeps the strategies pure and keeps this a
                    // projection the in-memory provider can still shape.
                    TileIsWater = force.CampaignMap.Biome.IsWater,
                    // Off the Geography navigation rather than the FK, which is the only way to reach the flag and the name. The FK is required,
                    // so this stays an INNER JOIN and no tile can drop out of the projection by having no geography row.
                    TileGeographyIsTraversable = force.CampaignMap.Geography.IsTraversable,
                    TileGeographyName = force.CampaignMap.Geography.Name,
                    TileOwnedByPlayerId = force.CampaignMap.OwnedByPlayerId,
                    TileOwnerFactionName = force.CampaignMap.OwnedBy == null ? null : force.CampaignMap.OwnedBy.FactionName,
                    // The same test the campaign step refuses it on.
                    IsInBattle = force.BattleId != null,
                    BuildingStructureName = force.BuildingStructureInstance == null ? null : force.BuildingStructureInstance.Structure.Name,
                    BuildingStructureCode = force.BuildingStructureInstance == null ? null : force.BuildingStructureInstance.Structure.Code
                });
        }
    }

    /// <summary>
    /// Replaces the faction name of any tile owner the Player has not met, since a refusal would otherwise introduce them.
    /// </summary>
    private async Task<List<ForceActionForce>> HideUnmetTileOwnersAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        List<ForceActionForce> forces,
        CancellationToken cancelToken)
    {
        if (!forces.Exists(force => force.TileOwnedByPlayerId is int ownerPlayerId && ownerPlayerId != playerId))
        {
            return forces;
        }

        IReadOnlySet<int> unmetPlayerIds = await relationshipReader.GetUnmetPlayerIdsAsync(context, gameId, playerId, cancelToken);

        return forces.ConvertAll(force => force.TileOwnedByPlayerId is int ownerPlayerId && unmetPlayerIds.Contains(ownerPlayerId)
            ? force with { TileOwnerFactionName = UnknownPeople.DISPLAY_NAME }
            : force);
    }

    /// <summary>
    /// Reads the formation sizes of each commissioned organisation once. One that cannot be read has none.
    /// </summary>
    private async Task<IReadOnlyDictionary<int, IReadOnlyCollection<int>>> ReadTierSizesAsync(int playerId, IEnumerable<ForceActionForce> forces, CancellationToken cancelToken)
    {
        int[] commissionedTagIds = [.. forces.Select(force => force.Organisation).OfType<ForceActionOrganisation>().Where(organisation => !organisation.IsUnled).Select(organisation => organisation.TagId).Distinct()];

        var sizesByTagId = new Dictionary<int, IReadOnlyCollection<int>>();

        foreach (int tagId in commissionedTagIds)
        {
            sizesByTagId[tagId] = await FormationSizes.ReadAsync(mediator, playerId, tagId, cancelToken);
        }

        return sizesByTagId;
    }

    private static ForceActionForce WithTierSizes(ForceActionForce force, IReadOnlyDictionary<int, IReadOnlyCollection<int>> sizesByTagId)
    {
        return force.Organisation is ForceActionOrganisation organisation && sizesByTagId.TryGetValue(organisation.TagId, out IReadOnlyCollection<int>? tierSizes)
            ? force with { Organisation = organisation with { TierSizes = tierSizes } }
            : force;
    }

    /// <summary>
    /// The occupied tiles where the Player has spotted an enemy Force, including one already in battle there.
    /// </summary>
    private async Task<IReadOnlySet<int>> GetTileIdsWithSpottedEnemyAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<int> occupiedTileIds,
        CancellationToken cancelToken)
    {
        IReadOnlySet<int> spottedCommandIds = await spottedForceReader.GetSpottedCommandIdsAsync(context, gameId, playerId, cancelToken);

        var enemies = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == gameId && occupiedTileIds.Contains(unit.CampaignMapTileId) && unit.PlayerId != playerId && unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => new { unit.CommandId, unit.CampaignMapTileId })
            .ToListAsync(cancelToken);

        return enemies.Where(enemy => spottedCommandIds.Contains(enemy.CommandId)).Select(enemy => enemy.CampaignMapTileId).ToHashSet();
    }
}
