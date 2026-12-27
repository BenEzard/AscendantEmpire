using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.UnitComponents.Classes;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Services;

/// <inheritdoc cref="ISettlementRecruitmentService" />
internal class SettlementRecruitmentService(
    ILogger<SettlementRecruitmentService> logger,
    IMediator mediator,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IOwnCampaignTurnService ownCampaignTurnService,
    ISightDataReader sightDataReader,
    ISpottedForceReader spottedForceReader,
    IForceLifecycleWriter forceLifecycleWriter
) : ISettlementRecruitmentService
{
    private static readonly MoveDirection[] _ORTHOGONAL_DIRECTIONS = [MoveDirection.North, MoveDirection.East, MoveDirection.South, MoveDirection.West];

    /// <inheritdoc />
    public Task<ServiceResultBase> RecruitUnitAsync(int gameId, int playerId, int settlementId, UnitToRecruit unit, CancellationToken cancelToken)
    {
        return RecruitAsync(gameId, playerId, settlementId, [unit], isCommand: false, cancelToken);
    }

    /// <inheritdoc />
    public Task<ServiceResultBase> RecruitCommandAsync(int gameId, int playerId, int settlementId, IReadOnlyCollection<UnitToRecruit> units, CancellationToken cancelToken)
    {
        return RecruitAsync(gameId, playerId, settlementId, units, isCommand: true, cancelToken);
    }

    private async Task<ServiceResultBase> RecruitAsync(
        int gameId,
        int playerId,
        int settlementId,
        IReadOnlyCollection<UnitToRecruit> units,
        bool isCommand,
        CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // A rival's, razed or unfinished Settlement all read as not found, so the endpoint cannot reveal where a rival's are.
        var settlement = await context.Settlements
            .AsNoTracking()
            .WhereComplete()
            .Where(s => s.Id == settlementId && s.GameId == gameId)
            .Where(s => s.StructureInstance.OwnedByPlayerId == playerId && s.StructureInstance.RemovedOnTurnId == null)
            .Select(s => new { s.Tier, s.StructureInstance.CampaignMapTileId })
            .FirstOrDefaultAsync(cancelToken);

        if (settlement is null)
        {
            logger.LogWarning("Settlement Id {SettlementId} is not a finished one Player Id {PlayerId} holds in Game Id {GameId}.", settlementId, playerId, gameId);

            return ServiceResultBase.NotFound($"Settlement {settlementId} was not found.");
        }

        if (settlement.Tier == SettlementTier.Camp)
        {
            return Refuse(playerId, settlementId, ["A camp cannot recruit. A village or larger is needed."]);
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(
            gameId,
            playerId,
            isCommand ? "recruit a command" : "recruit a unit",
            cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return turnResult;
        }

        (int playerTurnId, int roundNumber) = turnResult.SuccessValue;

        int[] templateIds = [.. units.Select(unit => unit.UnitTemplateId).Distinct()];

        var templates = await context.UnitTemplates
            .AsNoTracking()
            .WhereAvailableTo(context, gameId, playerId)
            .Where(t => templateIds.Contains(t.Id) && t.Compiled != null)
            .Select(t => new { t.Id, t.Compiled!.DisplayName, t.Compiled.MovementDomain, t.Compiled.BattlefieldMovementPoints, t.Compiled.OrganisationTag })
            .ToDictionaryAsync(t => t.Id, cancelToken);

        foreach (int templateId in templateIds)
        {
            if (templates.ContainsKey(templateId) == false)
            {
                logger.LogWarning("Unit Template Id {UnitTemplateId} is not one Player Id {PlayerId} can recruit.", templateId, playerId);

                return ServiceResultBase.NotFound($"Unit template {templateId} is not one you can recruit.");
            }
        }

        if (CommandDomainRules.CanShareCommand(templates.Values.Select(template => template.MovementDomain)) == false)
        {
            return Refuse(playerId, settlementId, [CommandDomainRules.REFUSAL]);
        }

        foreach (UnitToRecruit unit in units.Distinct())
        {
            var template = templates[unit.UnitTemplateId];
            ServiceResultBase sizeResult = await ValidateSizeAsync(playerId, settlementId, unit, template.OrganisationTag, cancelToken);

            if (sizeResult.HasSucceeded == false)
            {
                // Among several Units, the player needs telling which one was refused.
                return isCommand
                    ? new ServiceResultBase { StatusCode = sizeResult.StatusCode, Errors = [.. sizeResult.Errors.Select(error => $"{template.DisplayName}: {error}")] }
                    : sizeResult;
            }
        }

        if (templates.Values.Any(template => template.MovementDomain is DomainType.Water or DomainType.BelowWater)
            && await CanSailFromAsync(context, gameId, settlement.CampaignMapTileId, cancelToken) == false)
        {
            return Refuse(playerId, settlementId, ["Ships can only be recruited beside water or on a large river."]);
        }

        // The same stop-gap a step has: until joining a Battle is built (COMM-4), nothing may appear on its tile.
        bool isBattleUnderWay = await context.Battles
            .AsNoTracking()
            .AnyAsync(b => b.GameId == gameId && b.CampaignMapTileId == settlement.CampaignMapTileId && b.ConcludedAtRoundNumber == null, cancelToken);

        if (isBattleUnderWay)
        {
            return Refuse(playerId, settlementId, ["A battle is under way at this settlement, so it cannot recruit."]);
        }

        // Only an enemy the Player has spotted counts, so a refusal cannot give away a hidden one.
        IReadOnlyCollection<UnitInstance> spottedEnemies = await spottedForceReader.GetDefendersOnTileAsync(
            context,
            gameId,
            playerId,
            settlement.CampaignMapTileId,
            cancelToken);

        if (spottedEnemies.Count > 0)
        {
            return Refuse(playerId, settlementId, ["An enemy force is standing at this settlement, so it cannot recruit."]);
        }

        // Reached only through its Units, so it is saved with them or not at all.
        Command? command = isCommand
            ? new Command { GameId = gameId, OwnerPlayerId = playerId, CampaignMapTileId = settlement.CampaignMapTileId }
            : null;

        int civiliansAssetId = await PopulationAssetCodes.GetCiviliansAssetIdAsync(context, cancelToken);

        List<UnitInstance> recruits =
        [
            .. units.Select(unit => new UnitInstance
            {
                GameId = gameId,
                PlayerId = playerId,
                PopulationAssetId = civiliansAssetId,
                NationalityPlayerId = playerId,
                CampaignMapTileId = settlement.CampaignMapTileId,
                HomeSettlementId = settlementId,
                UnitTemplateId = unit.UnitTemplateId,
                InitialStrength = unit.Troops,
                HealthyCount = unit.Troops,
                InjuredCount = 0,
                // Stamped as already granted this Round, so its first allowance is next Turn's.
                CampaignMovementRemaining = 0,
                CampaignMovementAtTurnStart = 0,
                CampaignMovementReplenishedOnRound = roundNumber,
                BattleMovementRemaining = templates[unit.UnitTemplateId].BattlefieldMovementPoints,
                Command = command
            })
        ];

        ServiceResultBase createResult = await forceLifecycleWriter.CreateAsync(context, recruits, playerTurnId, cancelToken);

        if (createResult.HasSucceeded == false)
        {
            logger.LogError("Could not create the {UnitCount} Unit(s) Player Id {PlayerId} recruited at Settlement Id {SettlementId}: {Errors}",
                recruits.Count, playerId, settlementId, string.Join("; ", createResult.Errors));

            return ServiceResultBase.Fail(createResult.Errors.Prepend(isCommand ? "The command could not be recruited." : "The unit could not be recruited."));
        }

        logger.LogInformation("Player Id {PlayerId} recruited Unit Instance Ids {UnitInstanceIds} at Settlement Id {SettlementId}, under Command Id {CommandId}.",
            playerId, string.Join(", ", recruits.Select(recruit => recruit.Id)), settlementId, command?.Id);

        return ServiceResultBase.Created();
    }

    /// <summary>
    /// Refuses a size the Unit's organisation does not allow: one of the Player's own tier sizes when commissioned, a multiple of the tag's base when unled.
    /// </summary>
    private async Task<ServiceResultBase> ValidateSizeAsync(int playerId, int settlementId, UnitToRecruit unit, Tag? organisationTag, CancellationToken cancelToken)
    {
        if (organisationTag is null)
        {
            return Refuse(playerId, settlementId, ["This unit has no military organisation."]);
        }

        if (organisationTag.LeadershipModel == LeadershipModel.Unled)
        {
            List<string> sizeErrors = UnledSpawnRules.ValidateSize(organisationTag, unit.Troops);

            return sizeErrors.Count == 0 ? ServiceResultBase.Succeed() : Refuse(playerId, settlementId, sizeErrors);
        }

        ServiceResult<OrganisationStructureView> structureResult = await mediator.Send(new GetOrganisationStructureRequest(playerId, organisationTag.Id), cancelToken);

        if (structureResult.HasSucceeded == false || structureResult.SuccessValue is null)
        {
            logger.LogError("Could not read the organisation of Tag Id {TagId} for Player Id {PlayerId}: {Errors}",
                organisationTag.Id, playerId, string.Join("; ", structureResult.Errors));

            return structureResult;
        }

        List<int> legalSizes = GetTierSizes(structureResult.SuccessValue);

        if (legalSizes.Count == 0)
        {
            return Refuse(playerId, settlementId, ["This unit's smallest formation is larger than your officers can lead."]);
        }

        return legalSizes.Contains(unit.Troops)
            ? ServiceResultBase.Succeed()
            : Refuse(playerId, settlementId, [$"This unit can only be recruited at these sizes: {string.Join(", ", legalSizes)}."]);
    }

    /// <summary>The troops in one formation of each tier the Player may field, smallest first.</summary>
    /// <remarks>
    /// Stops at the first tier too large for the officer who leads it, since every tier above contains it.
    /// </remarks>
    private static List<int> GetTierSizes(OrganisationStructureView structure)
    {
        List<int> sizes = [];
        long size = 1;

        foreach (OrganisationTierView tier in structure.Tiers.OrderBy(tier => tier.TierIndex).Take(structure.MaxTiers))
        {
            size *= tier.Multiplier;

            int maximumSize = structure.RankMaxSoldiers.ElementAtOrDefault(tier.TierIndex - 1) ?? int.MaxValue;

            if (size > maximumSize)
            {
                break;
            }

            sizes.Add((int)size);
        }

        return sizes;
    }

    /// <summary>
    /// Whether a ship on the tile could leave it, onto water or along a Large river, by the rules <see cref="RiverMovementRules.GetSailingRefusal"/> judges its steps by.
    /// </summary>
    private async Task<bool> CanSailFromAsync(AscendantEmpireContext context, int gameId, int tileId, CancellationToken cancelToken)
    {
        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, gameId, cancelToken);

        if (geometry is null)
        {
            return false;
        }

        Coord origin = geometry.GetCoord(tileId);

        IReadOnlyCollection<Coord> neighbours = MapDirections.GetNeighbours(origin, geometry.Width, geometry.Height, geometry.WrapsHorizontally, geometry.WrapsVertically);
        int[] tileIds = [tileId, .. neighbours.Select(geometry.GetCampaignMapId)];

        var tiles = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == gameId && tileIds.Contains(tile.CampaignMapId))
            .Select(tile => new
            {
                tile.CampaignMapId,
                tile.SouthRiver,
                tile.EastRiver,
                BiomeIsWater = tile.Biome.IsWater,
                GeographyIsWater = tile.Geography.IsWater,
                BiomeIsTraversable = tile.Biome.IsTraversable,
                GeographyIsTraversable = tile.Geography.IsTraversable
            })
            .ToDictionaryAsync(tile => geometry.GetCoord(tile.CampaignMapId), cancelToken);

        RiverEdges riverEdges = RiverEdges.Create(
            origin,
            tiles.ToDictionary(tile => tile.Key, tile => new TileRiverEdges(tile.Value.SouthRiver, tile.Value.EastRiver)),
            geometry.Width,
            geometry.Height,
            geometry.WrapsHorizontally,
            geometry.WrapsVertically);

        return _ORTHOGONAL_DIRECTIONS.Any(direction =>
            MapDirections.TryGetNeighbour(origin, direction, geometry.Width, geometry.Height, geometry.WrapsHorizontally, geometry.WrapsVertically, out Coord? neighbour)
            && tiles.TryGetValue(neighbour!, out var target)
            && CampaignTileTerrain.IsImpassable(target.BiomeIsTraversable, target.GeographyIsTraversable) == false
            && (CampaignTileTerrain.IsWater(target.BiomeIsWater, target.GeographyIsWater) || RiverMovementRules.Evaluate(riverEdges, direction).Along == RiverWidth.Large));
    }

    private ServiceResultBase Refuse(int playerId, int settlementId, IReadOnlyCollection<string> reasons)
    {
        logger.LogInformation("Refused Player Id {PlayerId} recruitment at Settlement Id {SettlementId}: {Reasons}", playerId, settlementId, string.Join("; ", reasons));

        return ServiceResultBase.Fail(reasons);
    }
}
