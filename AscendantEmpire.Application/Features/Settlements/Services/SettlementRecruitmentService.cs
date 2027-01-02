using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.UnitComponents.Classes;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;
using AscendantEmpire.BackendContracts.Settlements.CreateCommand;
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
    public async Task<ServiceResult<CreateCommandResult>> RecruitCommandAsync(
        int gameId,
        int playerId,
        int settlementId,
        IReadOnlyCollection<UnitToRecruit> units,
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

            return ServiceResult<CreateCommandResult>.NotFound($"Settlement {settlementId} was not found.");
        }

        if (settlement.Tier == SettlementTier.Camp)
        {
            return Refuse(playerId, settlementId, ["A camp cannot recruit. A village or larger is needed."]);
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(gameId, playerId, "recruit a command", cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return new ServiceResult<CreateCommandResult> { StatusCode = turnResult.StatusCode, Errors = turnResult.Errors };
        }

        (int playerTurnId, int roundNumber) = turnResult.SuccessValue;

        int[] templateIds = [.. units.Select(unit => unit.UnitTemplateId).Distinct()];

        var templates = await context.UnitTemplates
            .AsNoTracking()
            .WhereAvailableTo(context, gameId, playerId)
            .Where(t => templateIds.Contains(t.Id) && t.Compiled != null)
            .Select(t => new { t.Id, t.Compiled!.DisplayName, t.Compiled.MovementDomain, t.Compiled.OrganisationTag })
            .ToDictionaryAsync(t => t.Id, cancelToken);

        foreach (int templateId in templateIds)
        {
            if (templates.ContainsKey(templateId) == false)
            {
                logger.LogWarning("Unit Template Id {UnitTemplateId} is not one Player Id {PlayerId} can recruit.", templateId, playerId);

                return ServiceResult<CreateCommandResult>.NotFound($"Unit template {templateId} is not one you can recruit.");
            }
        }

        if (CommandDomainRules.CanShareCommand(templates.Values.Select(template => template.MovementDomain)) == false)
        {
            return Refuse(playerId, settlementId, [CommandDomainRules.REFUSAL]);
        }

        int? troopLimit = await CommandTroopLimits.ReadLimitAsync(context, playerId, templates.Values.Select(template => template.MovementDomain), cancelToken);

        foreach (UnitToRecruit unit in units.Distinct())
        {
            var template = templates[unit.UnitTemplateId];
            ServiceResultBase sizeResult = await ValidateSizeAsync(playerId, settlementId, unit, template.OrganisationTag, troopLimit, cancelToken);

            if (sizeResult.HasSucceeded == false)
            {
                // Among several Units, the player needs telling which one was refused.
                return new ServiceResult<CreateCommandResult>
                {
                    StatusCode = sizeResult.StatusCode,
                    Errors = [.. sizeResult.Errors.Select(error => $"{template.DisplayName}: {error}")]
                };
            }
        }

        long countedTroops = CommandTroopLimits.CountTroops(units.Select(unit => (templates[unit.UnitTemplateId].OrganisationTag, unit.Troops)));

        if (CommandTroopLimits.IsWithinLimit(countedTroops, troopLimit) == false)
        {
            return Refuse(playerId, settlementId, [$"Your highest officer rank can lead at most {troopLimit} troops, and you asked for {countedTroops} that count towards this."]);
        }

        (int, Tag?, DomainType)[] designs = [.. templates.Values.Select(template => (template.Id, template.OrganisationTag, template.MovementDomain))];

        if (await OfficerChain.CanLeadTogetherAsync(context, playerId, designs, cancelToken) == false)
        {
            return Refuse(playerId, settlementId, ["Your officers can each lead only one type of unit. Recruit each type as a Command of its own, or unlock a higher rank."]);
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
        var command = new Command { GameId = gameId, OwnerPlayerId = playerId, CampaignMapTileId = settlement.CampaignMapTileId };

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
                CampaignMovementAtModeEntry = 0,
                CampaignMovementReplenishedOnRound = roundNumber,
                Command = command
            })
        ];

        await OfficerChain.AppointAsync(
            context,
            mediator,
            command,
            [.. recruits.Select(recruit => new UnitToLead(recruit, templates[recruit.UnitTemplateId].OrganisationTag, templates[recruit.UnitTemplateId].MovementDomain))],
            cancelToken);

        ServiceResultBase createResult = await forceLifecycleWriter.CreateAsync(context, recruits, playerTurnId, cancelToken);

        if (createResult.HasSucceeded == false)
        {
            logger.LogError("Could not create the {UnitCount} Unit(s) Player Id {PlayerId} recruited at Settlement Id {SettlementId}: {Errors}",
                recruits.Count, playerId, settlementId, string.Join("; ", createResult.Errors));

            return ServiceResult<CreateCommandResult>.Fail(createResult.Errors.Prepend("The command could not be recruited."));
        }

        logger.LogInformation("Player Id {PlayerId} recruited Unit Instance Ids {UnitInstanceIds} at Settlement Id {SettlementId}, under Command Id {CommandId}.",
            playerId, string.Join(", ", recruits.Select(recruit => recruit.Id)), settlementId, command.Id);

        var firstTemplate = templates[units.First().UnitTemplateId];

        return ServiceResult<CreateCommandResult>.Created(new CreateCommandResult
        {
            ForceName = ForceNaming.Describe(command.Name, units.Count, firstTemplate.DisplayName, firstTemplate.OrganisationTag?.LeadershipModel)
        });
    }

    /// <summary>
    /// Refuses a size the Unit's organisation does not allow: a multiple of the Player's own smallest formation when commissioned, or of the tag's base when unled.
    /// </summary>
    private async Task<ServiceResultBase> ValidateSizeAsync(
        int playerId,
        int settlementId,
        UnitToRecruit unit,
        Tag? organisationTag,
        int? troopLimit,
        CancellationToken cancelToken)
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

        List<int> formationSizes = FormationSizes.For(structureResult.SuccessValue);

        if (formationSizes.Count == 0)
        {
            return Refuse(playerId, settlementId, ["This unit's smallest formation is larger than your officers can lead."]);
        }

        int smallestFormation = formationSizes[0];

        if (CommandTroopLimits.IsCommissionedSizeAllowed(unit.Troops, smallestFormation, troopLimit))
        {
            return ServiceResultBase.Succeed();
        }

        string upToLimit = troopLimit is null ? "" : $", up to the {troopLimit} troops your highest officer rank can lead";

        return Refuse(playerId, settlementId, [$"This unit can only be recruited in multiples of {smallestFormation}{upToLimit} (got {unit.Troops})."]);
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

    private ServiceResult<CreateCommandResult> Refuse(int playerId, int settlementId, IReadOnlyCollection<string> reasons)
    {
        logger.LogInformation("Refused Player Id {PlayerId} recruitment at Settlement Id {SettlementId}: {Reasons}", playerId, settlementId, string.Join("; ", reasons));

        return ServiceResult<CreateCommandResult>.Fail(reasons);
    }
}
