using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementTerritory;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record GetSettlementTerritoryRequest(
    int GameId,
    int PlayerId,
    int SettlementId
) : IRequest<ServiceResult<SettlementTerritory>>;

internal class GetSettlementTerritoryRequestValidator : Validator<GetSettlementTerritoryRequest>
{
    public GetSettlementTerritoryRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.SettlementId)
            .GreaterThan(0).WithMessage("Settlement Id is required.");
    }
}

/// <summary>
/// The tiles one of the Player's Settlements owns, and the ring of tiles around them, for the Settlement Manager's Territory page.
/// </summary>
/// <remarks>
/// <para>
/// <b>Territory</b> is every tile whose <c>OwnedBySettlementId</c> is this Settlement, plus the Settlement's own tile. It is not assumed to be a square: a neighbour
/// asserting first, a rival's ground and the map edge all cut into it, and tiles bought later will sit outside any radius. The <b>ring</b> is every tile within one
/// step of a territory tile, diagonals included, that is not itself territory: the ground the Settlement could take next.
/// </para>
/// <para>
/// <b>Territory is shown in full</b>, sight or no sight, because it is the Player's own ground. <b>The ring follows the campaign map's fog</b>: nothing on a tile never
/// explored; terrain, rivers and undepleted yields on one explored but out of sight; and ownership, live structures and what is really left on one in sight. Sight goes
/// through <see cref="IFieldOfViewService"/>, the rules the live map read uses, so this page can never disclose a tile the map shows fogged.
/// </para>
/// <para>
/// Yields are worked out as <c>GetTileSustenanceHandler</c> works them out: the Player's values from <see cref="IPlayerYieldValueReader"/>, rivers added through
/// <see cref="RiverSustenanceBonus"/>, and on wild land in sight what has been taken removed. Map resources and remembered structures are not carried: the client already
/// holds both, under the same fog rules, keyed by world coordinate.
/// </para>
/// <para>
/// A Settlement the Player does not hold, or one that has been razed, is reported as not found, so the endpoint cannot be used to learn where a rival's Settlements are.
/// </para>
/// </remarks>
internal class GetSettlementTerritoryHandler(
    ILogger<GetSettlementTerritoryHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ISightDataReader sightDataReader,
    IFieldOfViewService fieldOfViewService,
    IPlayerYieldValueReader yieldValueReader,
    ICampaignRiverReader campaignRiverReader
) : IRequestHandler<GetSettlementTerritoryRequest, ServiceResult<SettlementTerritory>>
{
    private const int _RING_RADIUS = 1;

    public async Task<ServiceResult<SettlementTerritory>> Handle(GetSettlementTerritoryRequest request, CancellationToken cancelToken)
    {
        var validator = new GetSettlementTerritoryRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(GetSettlementTerritoryRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<SettlementTerritory>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        var settlement = await context.Settlements
            .AsNoTracking()
            .Where(s => s.Id == request.SettlementId && s.GameId == request.GameId)
            .Select(s => new
            {
                s.StructureInstance.OwnedByPlayerId,
                s.StructureInstance.CampaignMapTileId,
                s.StructureInstance.RemovedOnTurnId
            })
            .FirstOrDefaultAsync(cancelToken);

        if (settlement is null || settlement.OwnedByPlayerId != request.PlayerId || settlement.RemovedOnTurnId != null)
        {
            logger.LogWarning("Settlement {SettlementId} is not one Player {PlayerId} holds in Game {GameId}", request.SettlementId, request.PlayerId, request.GameId);

            return ServiceResult<SettlementTerritory>.NotFound($"Settlement {request.SettlementId} was not found.");
        }

        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, request.GameId, cancelToken);

        if (geometry is null)
        {
            logger.LogWarning("Game {GameId} was not found while reading Settlement {SettlementId}'s territory", request.GameId, request.SettlementId);

            return ServiceResult<SettlementTerritory>.NotFound($"Game Id {request.GameId} was not found.");
        }

        ServiceResult<IReadOnlyCollection<ObserverFieldOfView>> fieldOfViewResult = await fieldOfViewService.GetPlayerFieldOfViewAsync(request.GameId, request.PlayerId, geometry, cancelToken);

        if (fieldOfViewResult.HasSucceeded == false)
        {
            const string error = "Error working out what a Player's Observers can see while reading a Settlement's territory.";
            logger.LogWarning(error);

            return ServiceResult<SettlementTerritory>.Fail(fieldOfViewResult.Errors.Prepend(error));
        }

        Coord origin = geometry.GetCoord(settlement.CampaignMapTileId);

        List<int> ownedTileIds = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == request.GameId && tile.OwnedBySettlementId == request.SettlementId)
            .Select(tile => tile.CampaignMapId)
            .ToListAsync(cancelToken);

        // The Settlement's own tile is always territory, so a tile whose ownership has not been asserted yet still has something to draw around.
        HashSet<int> territoryIds = [.. ownedTileIds, settlement.CampaignMapTileId];

        HashSet<int> ringIds = [.. territoryIds
            .SelectMany(id => SightRadius.GetSquare(geometry.GetCoord(id), _RING_RADIUS, geometry))
            .Select(geometry.GetCampaignMapId)
            .Where(id => territoryIds.Contains(id) == false)];

        List<int> tileIds = [.. territoryIds, .. ringIds];

        HashSet<int> observedIds = [.. fieldOfViewResult.SuccessValue!.SelectMany(view => view.SeenTiles).Select(tile => tile.CampaignMapId)];

        HashSet<int> exploredIds = [.. await context.PlayerCampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == request.GameId && tile.PlayerId == request.PlayerId && tileIds.Contains(tile.CampaignMapId) && tile.FirstSeenOnTurnId != null)
            .Select(tile => tile.CampaignMapId)
            .ToListAsync(cancelToken)];

        exploredIds.UnionWith(territoryIds);

        IReadOnlyDictionary<(int X, int Y), SightTerrain> terrainByCoord = await sightDataReader.GetTerrainAsync(context, request.GameId, tileIds, cancelToken);

        Dictionary<int, TileHolding> holdingById = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tileIds.Contains(tile.CampaignMapId))
            .ToDictionaryAsync(tile => tile.CampaignMapId, tile => new TileHolding(tile.OwnedByPlayerId, tile.OccupiedByPlayerId), cancelToken);

        IReadOnlyDictionary<Coord, TileRivers> riversByCoord = await campaignRiverReader.GetTileRiversAsync(
            context,
            request.GameId,
            [.. exploredIds.Select(geometry.GetCoord)],
            geometry,
            cancelToken);

        // Live structures only where the Player can see them: their own territory, and ring tiles in sight.
        List<int> visibleIds = [.. tileIds.Where(id => territoryIds.Contains(id) || observedIds.Contains(id))];

        var structureRows = await context.StructureInstances
            .AsNoTracking()
            .Where(si => si.GameId == request.GameId && visibleIds.Contains(si.CampaignMapTileId) && si.BattleMapTileId == null && si.RemovedOnTurnId == null)
            .OrderBy(si => si.Position)
            .Select(si => new
            {
                si.CampaignMapTileId,
                si.Structure.Code,
                SettlementName = context.Settlements.Where(s => s.StructureInstanceId == si.Id).Select(s => s.Name).FirstOrDefault(),
                CompletionPercent = si.Structure.BuildPointsRequired <= 0 ? 0d : 100d * si.BuildPointsProgress / si.Structure.BuildPointsRequired
            })
            .ToListAsync(cancelToken);

        ILookup<int, SettlementTerritoryStructure> structuresByTileId = structureRows.ToLookup(
            row => row.CampaignMapTileId,
            row => new SettlementTerritoryStructure { StructureCode = row.Code, SettlementName = row.SettlementName, CompletionPercent = row.CompletionPercent });

        // What has been taken is only knowable on ground in sight, so depletion is read for those tiles alone.
        Dictionary<int, CampaignMapDepletion> depletionById = await context.CampaignMapDepletions
            .AsNoTracking()
            .Where(d => tileIds.Contains(d.CampaignMapId) && observedIds.Contains(d.CampaignMapId))
            .ToDictionaryAsync(d => d.CampaignMapId, cancelToken);

        PlayerYieldValues values = await yieldValueReader.GetValuesAsync(context, request.PlayerId, cancelToken);

        List<ISettlementTerritoryTile> tiles = [];

        foreach (int tileId in tileIds)
        {
            Coord coord = geometry.GetCoord(tileId);
            bool isTerritory = territoryIds.Contains(tileId);
            bool isObserved = observedIds.Contains(tileId);
            bool isExplored = exploredIds.Contains(tileId);
            bool isHoldingDisclosed = isTerritory || isObserved;

            TileHolding holding = holdingById.GetValueOrDefault(tileId) ?? new TileHolding(null, null);
            terrainByCoord.TryGetValue((coord.X, coord.Y), out SightTerrain? terrain);
            TileRivers? rivers = isExplored ? riversByCoord.GetValueOrDefault(coord) ?? TileRivers.None : null;

            tiles.Add(new SettlementTerritoryTile
            {
                X = coord.X,
                Y = coord.Y,
                OffsetX = GetOffset(coord.X, origin.X, geometry.Width, geometry.WrapsHorizontally),
                OffsetY = GetOffset(coord.Y, origin.Y, geometry.Height, geometry.WrapsVertically),
                IsTerritory = isTerritory,
                IsExplored = isExplored,
                IsObserved = isObserved,
                BiomeTypeId = isExplored ? terrain?.BiomeType : null,
                CampaignMapGeographyTypeId = isExplored ? terrain?.GeographyType : null,
                Rivers = rivers,
                OwnerPlayerId = isHoldingDisclosed ? holding.OwnedByPlayerId : null,
                IsOccupied = isHoldingDisclosed && holding.OccupiedByPlayerId != null,
                Structures = isHoldingDisclosed ? [.. structuresByTileId[tileId]] : [],
                Yields = isExplored && terrain is not null
                    ? GetYields(values, terrain, rivers, holding, isTerritory, isObserved, depletionById.GetValueOrDefault(tileId))
                    : null
            });
        }

        return ServiceResult<SettlementTerritory>.Succeed(new SettlementTerritory
        {
            SettlementId = request.SettlementId,
            OriginX = origin.X,
            OriginY = origin.Y,
            Tiles = [.. tiles.OrderBy(tile => tile.OffsetY).ThenBy(tile => tile.OffsetX)]
        });
    }

    /// <summary>
    /// How far <paramref name="value"/> is from <paramref name="origin"/> along one axis, taking the shorter way round when the axis wraps.
    /// </summary>
    internal static int GetOffset(int value, int origin, int size, bool wraps)
    {
        int offset = value - origin;

        if (wraps == false)
        {
            return offset;
        }

        offset = MapDirections.Modulo(offset, size);

        return offset > size / 2 ? offset - size : offset;
    }

    /// <summary>
    /// The Player's yields from one explored tile.
    /// </summary>
    /// <remarks>
    /// Managed land never depletes, so what the Player knows of it is exact whenever its holding is known. Wild land in sight has what was taken removed; wild land out
    /// of sight, or ground whose holding the Player cannot see, reports the undepleted yield as an estimate.
    /// </remarks>
    private static SettlementTerritoryYields GetYields(
        PlayerYieldValues values,
        SightTerrain terrain,
        TileRivers? rivers,
        TileHolding holding,
        bool isTerritory,
        bool isObserved,
        CampaignMapDepletion? depletion)
    {
        bool isManaged = ManagedLand.IsManaged(holding.OwnedByPlayerId, holding.OccupiedByPlayerId);
        bool isHoldingKnown = isTerritory || isObserved;
        CampaignMapDepletion? taken = isObserved && isManaged == false ? depletion : null;
        bool isWater = CampaignTileTerrain.IsWater(terrain.BiomeIsWater, terrain.GeographyIsWater);

        return new SettlementTerritoryYields
        {
            Forage = GetFood(values, terrain.BiomeType, SustenanceResource.Forage, taken, rivers, isWater),
            Hunt = GetFood(values, terrain.BiomeType, SustenanceResource.Hunt, taken, rivers, isWater),
            Fish = GetFood(values, terrain.BiomeType, SustenanceResource.Fish, taken, rivers, isWater),
            Fodder = GetFood(values, terrain.BiomeType, SustenanceResource.Fodder, taken, rivers, isWater),
            Wood = values.GetValue(terrain.BiomeType, MaterialResource.Wood)?.ToDecimal(),
            Stone = values.GetValue(terrain.BiomeType, MaterialResource.Stone)?.ToDecimal(),
            Bone = values.GetValue(terrain.BiomeType, MaterialResource.Bone)?.ToDecimal(),
            IsEstimated = isObserved == false && (isHoldingKnown == false || isManaged == false)
        };
    }

    private static decimal? GetFood(PlayerYieldValues values, BiomeType biome, SustenanceResource resource, CampaignMapDepletion? depletion, TileRivers? rivers, bool isWater)
    {
        ScaledAmount? effectiveValue = RiverSustenanceBonus.Apply(values.GetValue(biome, resource), values.GetValue(biome, TileResource.RiverFish), resource, rivers, isWater);

        return YieldValueCalculator.CalculateAvailableValue(effectiveValue, DepletionTaken.GetTaken(depletion, resource))?.ToDecimal();
    }

    private sealed record TileHolding(int? OwnedByPlayerId, int? OccupiedByPlayerId);
}
