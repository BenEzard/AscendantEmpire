using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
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

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record CreateUnitRequest(int GameId, int PlayerId, int SettlementId, int UnitTemplateId, int Troops) : IRequest<ServiceResultBase>;

internal class CreateUnitRequestValidator : Validator<CreateUnitRequest>
{
    public CreateUnitRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.SettlementId)
            .GreaterThan(0).WithMessage("Settlement Id is required.");

        RuleFor(x => x.UnitTemplateId)
            .GreaterThan(0).WithMessage("Unit Template Id is required.");

        RuleFor(x => x.Troops)
            .GreaterThan(0).WithMessage("The number of troops must be greater than zero.");
    }
}

/// <summary>
/// Recruits a Unit in one of the Player's finished Settlements, standing on the Settlement's own tile.
/// </summary>
/// <remarks>
/// <para>
/// The Unit cannot move until the Player's next Turn. It is raised from the Player's own civilians, but costs nothing yet: neither the Settlement's population nor its
/// stockpile changes, and the officers a larger size would need are not checked.
/// </para>
/// <para>A camp cannot recruit, and a ship can only be recruited where it could sail away.</para>
/// </remarks>
internal class CreateUnitHandler(
    ILogger<CreateUnitHandler> logger,
    IMediator mediator,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IOwnCampaignTurnService ownCampaignTurnService,
    ISightDataReader sightDataReader,
    ISpottedForceReader spottedForceReader,
    IForceLifecycleWriter forceLifecycleWriter
) : IRequestHandler<CreateUnitRequest, ServiceResultBase>
{
    private static readonly MoveDirection[] _ORTHOGONAL_DIRECTIONS = [MoveDirection.North, MoveDirection.East, MoveDirection.South, MoveDirection.West];

    public async Task<ServiceResultBase> Handle(CreateUnitRequest request, CancellationToken cancelToken)
    {
        var validator = new CreateUnitRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            logger.LogWarning("Validation failed for {Request}: {Errors}", nameof(CreateUnitRequest), string.Join("; ", errors));

            return ServiceResultBase.Fail(errors.Prepend($"Validation failed for {nameof(CreateUnitRequest)}."));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // A rival's, razed or unfinished Settlement all read as not found, so the endpoint cannot reveal where a rival's are.
        var settlement = await context.Settlements
            .AsNoTracking()
            .WhereComplete()
            .Where(s => s.Id == request.SettlementId && s.GameId == request.GameId)
            .Where(s => s.StructureInstance.OwnedByPlayerId == request.PlayerId && s.StructureInstance.RemovedOnTurnId == null)
            .Select(s => new { s.Tier, s.StructureInstance.CampaignMapTileId })
            .FirstOrDefaultAsync(cancelToken);

        if (settlement is null)
        {
            logger.LogWarning("Settlement Id {SettlementId} is not a finished one Player Id {PlayerId} holds in Game Id {GameId}.", request.SettlementId, request.PlayerId, request.GameId);

            return ServiceResultBase.NotFound($"Settlement {request.SettlementId} was not found.");
        }

        if (settlement.Tier == SettlementTier.Camp)
        {
            return Refuse(request, ["A camp cannot recruit. A village or larger is needed."]);
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "recruit a unit", cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return turnResult;
        }

        (int playerTurnId, int roundNumber) = turnResult.SuccessValue;

        var template = await context.UnitTemplates
            .AsNoTracking()
            .WhereAvailableTo(context, request.GameId, request.PlayerId)
            .Where(t => t.Id == request.UnitTemplateId && t.Compiled != null)
            .Select(t => new { t.Compiled!.MovementDomain, t.Compiled.BattlefieldMovementPoints, t.Compiled.OrganisationTag })
            .FirstOrDefaultAsync(cancelToken);

        if (template is null)
        {
            logger.LogWarning("Unit Template Id {UnitTemplateId} is not one Player Id {PlayerId} can recruit.", request.UnitTemplateId, request.PlayerId);

            return ServiceResultBase.NotFound($"Unit template {request.UnitTemplateId} is not one you can recruit.");
        }

        ServiceResultBase sizeResult = await ValidateSizeAsync(request, template.OrganisationTag, cancelToken);

        if (sizeResult.HasSucceeded == false)
        {
            return sizeResult;
        }

        if (template.MovementDomain is DomainType.Water or DomainType.BelowWater
            && await CanSailFromAsync(context, request.GameId, settlement.CampaignMapTileId, cancelToken) == false)
        {
            return Refuse(request, ["Ships can only be recruited beside water or on a large river."]);
        }

        // The same stop-gap a step has: until joining a Battle is built (COMM-4), nothing may appear on its tile.
        bool isBattleUnderWay = await context.Battles
            .AsNoTracking()
            .AnyAsync(b => b.GameId == request.GameId && b.CampaignMapTileId == settlement.CampaignMapTileId && b.ConcludedAtRoundNumber == null, cancelToken);

        if (isBattleUnderWay)
        {
            return Refuse(request, ["A battle is under way at this settlement, so it cannot recruit."]);
        }

        // Only an enemy the Player has spotted counts, so a refusal cannot give away a hidden one.
        IReadOnlyCollection<UnitInstance> spottedEnemies = await spottedForceReader.GetDefendersOnTileAsync(
            context,
            request.GameId,
            request.PlayerId,
            settlement.CampaignMapTileId,
            cancelToken);

        if (spottedEnemies.Count > 0)
        {
            return Refuse(request, ["An enemy force is standing at this settlement, so it cannot recruit."]);
        }

        var unit = new UnitInstance
        {
            GameId = request.GameId,
            PlayerId = request.PlayerId,
            PopulationAssetId = await PopulationAssetCodes.GetCiviliansAssetIdAsync(context, cancelToken),
            NationalityPlayerId = request.PlayerId,
            CampaignMapTileId = settlement.CampaignMapTileId,
            HomeSettlementId = request.SettlementId,
            UnitTemplateId = request.UnitTemplateId,
            InitialStrength = request.Troops,
            HealthyCount = request.Troops,
            InjuredCount = 0,
            // Stamped as already granted this Round, so its first allowance is next Turn's.
            CampaignMovementRemaining = 0,
            CampaignMovementAtTurnStart = 0,
            CampaignMovementReplenishedOnRound = roundNumber,
            BattleMovementRemaining = template.BattlefieldMovementPoints
        };

        ServiceResultBase createResult = await forceLifecycleWriter.CreateAsync(context, [unit], playerTurnId, cancelToken);

        if (createResult.HasSucceeded == false)
        {
            logger.LogError("Could not create the Unit Player Id {PlayerId} recruited at Settlement Id {SettlementId}: {Errors}",
                request.PlayerId, request.SettlementId, string.Join("; ", createResult.Errors));

            return ServiceResultBase.Fail(createResult.Errors.Prepend("The unit could not be recruited."));
        }

        logger.LogInformation("Player Id {PlayerId} recruited Unit Instance Id {UnitInstanceId} with {Troops} troops at Settlement Id {SettlementId}.",
            request.PlayerId, unit.Id, request.Troops, request.SettlementId);

        return ServiceResultBase.Created();
    }

    /// <summary>
    /// Refuses a size the Unit's organisation does not allow: one of the Player's own tier sizes when commissioned, a multiple of the tag's base when unled.
    /// </summary>
    private async Task<ServiceResultBase> ValidateSizeAsync(CreateUnitRequest request, Tag? organisationTag, CancellationToken cancelToken)
    {
        if (organisationTag is null)
        {
            return Refuse(request, ["This unit has no military organisation."]);
        }

        if (organisationTag.LeadershipModel == LeadershipModel.Unled)
        {
            List<string> sizeErrors = UnledSpawnRules.ValidateSize(organisationTag, request.Troops);

            return sizeErrors.Count == 0 ? ServiceResultBase.Succeed() : Refuse(request, sizeErrors);
        }

        ServiceResult<OrganisationStructureView> structureResult = await mediator.Send(new GetOrganisationStructureRequest(request.PlayerId, organisationTag.Id), cancelToken);

        if (structureResult.HasSucceeded == false || structureResult.SuccessValue is null)
        {
            logger.LogError("Could not read the organisation of Tag Id {TagId} for Player Id {PlayerId}: {Errors}",
                organisationTag.Id, request.PlayerId, string.Join("; ", structureResult.Errors));

            return structureResult;
        }

        List<int> legalSizes = GetTierSizes(structureResult.SuccessValue);

        if (legalSizes.Count == 0)
        {
            return Refuse(request, ["This unit's smallest formation is larger than your officers can lead."]);
        }

        return legalSizes.Contains(request.Troops)
            ? ServiceResultBase.Succeed()
            : Refuse(request, [$"This unit can only be recruited at these sizes: {string.Join(", ", legalSizes)}."]);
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

    private ServiceResultBase Refuse(CreateUnitRequest request, IReadOnlyCollection<string> reasons)
    {
        logger.LogInformation("Refused Player Id {PlayerId} a Unit of {Troops} from Unit Template Id {UnitTemplateId} at Settlement Id {SettlementId}: {Reasons}",
            request.PlayerId, request.Troops, request.UnitTemplateId, request.SettlementId, string.Join("; ", reasons));

        return ServiceResultBase.Fail(reasons);
    }
}
