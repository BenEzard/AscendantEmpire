using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.ForceOrders.Encounters;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Games;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Diplomacy.Handlers;

/// <summary>
/// A request for the tiles where the Player shares ground with an enemy they have discovered and not yet decided about.
/// </summary>
public record GetOpenEncountersRequest(int GameId, int PlayerId) : IRequest<ServiceResult<IReadOnlyCollection<Encounter>>>;

internal class GetOpenEncountersRequestValidator : Validator<GetOpenEncountersRequest>
{
    public GetOpenEncountersRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");
    }
}

/// <summary>
/// Works out which shared tiles the Player should be asked about now, one encounter per tile.
/// </summary>
/// <remarks>
/// <para>
/// Nothing is stored for an encounter: it is open while a spotted enemy on the tile has no answer on its spotting record. Outside the Player's own Turn the answer is an empty list.
/// </para>
/// <para>
/// Everything returned is about the enemies the Player has spotted. Whether they have been seen is judged from those same peoples alone, because saying so on the strength of somebody hidden would
/// reveal that they are there.
/// </para>
/// </remarks>
internal class GetOpenEncountersHandler(
    ILogger<GetOpenEncountersHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ICampaignTurnService campaignTurnService,
    ICoalitionResolver coalitionResolver,
    ISpottedForceReader spottedForceReader,
    IPlayerRelationshipReader relationshipReader
) : IRequestHandler<GetOpenEncountersRequest, ServiceResult<IReadOnlyCollection<Encounter>>>
{
    public async Task<ServiceResult<IReadOnlyCollection<Encounter>>> Handle(GetOpenEncountersRequest request, CancellationToken cancelToken)
    {
        var validator = new GetOpenEncountersRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            logger.LogWarning("Validation failed for {Request}. Errors: {Errors}", nameof(GetOpenEncountersRequest), string.Join("; ", errors));

            return ServiceResult<IReadOnlyCollection<Encounter>>.Fail(errors.Prepend($"Validation failed for {nameof(GetOpenEncountersRequest)}."));
        }

        ServiceResult<CurrentCampaignTurn> turnResult = await campaignTurnService.GetCurrentCampaignTurnAsync(request.GameId, cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue?.PlayerId != request.PlayerId)
        {
            return ServiceResult<IReadOnlyCollection<Encounter>>.Succeed([]);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        IReadOnlyCollection<SharedTile> sharedTiles = await GetUnansweredSharedTilesAsync(context, request, cancelToken);

        return ServiceResult<IReadOnlyCollection<Encounter>>.Succeed(sharedTiles.Count == 0 ? [] : await DescribeAsync(context, request, sharedTiles, cancelToken));
    }

    private async Task<IReadOnlyCollection<SharedTile>> GetUnansweredSharedTilesAsync(AscendantEmpireContext context, GetOpenEncountersRequest request, CancellationToken cancelToken)
    {
        List<PlayerSpottedForce> spottedForces = await context.PlayerSpottedForces
            .AsNoTracking()
            .Where(row => row.GameId == request.GameId && row.PlayerId == request.PlayerId)
            .ToListAsync(cancelToken);

        if (!spottedForces.Exists(row => row.AnsweredAtRound is null))
        {
            return [];
        }

        IReadOnlyCollection<VisionCoalition> coalitions = await coalitionResolver.ResolveAsync(context, request.GameId, cancelToken);
        int[] friendlyPlayerIds = [request.PlayerId, .. coalitions.Where(coalition => coalition.MemberPlayerIds.Contains(request.PlayerId)).SelectMany(coalition => coalition.MemberPlayerIds)];

        List<TileUnit> units = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == request.GameId && unit.HealthyCount + unit.InjuredCount > 0)
            .Where(unit => context.UnitInstances.Any(own =>
                own.GameId == request.GameId && own.PlayerId == request.PlayerId && own.CampaignMapTileId == unit.CampaignMapTileId && own.HealthyCount + own.InjuredCount > 0))
            .Where(unit => !context.Battles.Any(battle =>
                battle.GameId == request.GameId && battle.CampaignMapTileId == unit.CampaignMapTileId && battle.ConcludedAtRoundNumber == null))
            .OrderBy(unit => unit.Id)
            .Select(unit => new TileUnit(unit.Id, unit.CommandId, unit.PlayerId, unit.CampaignMapTileId, unit.BuildingStructureInstanceId != null))
            .ToListAsync(cancelToken);

        Dictionary<ForceKey, bool> isAnsweredByForce = spottedForces.ToDictionary(SpottedForceReader.KeyOf, row => row.AnsweredAtRound is not null);

        return [.. units
            .GroupBy(unit => unit.CampaignMapTileId)
            .Select(tile => new SharedTile(
                CampaignMapTileId: tile.Key,
                OwnUnits: [.. tile.Where(unit => unit.PlayerId == request.PlayerId)],
                SpottedEnemies: [.. tile.Where(unit => !friendlyPlayerIds.Contains(unit.PlayerId) && isAnsweredByForce.ContainsKey(unit.Force))]))
            .Where(tile => tile.SpottedEnemies.Any(enemy => !isAnsweredByForce[enemy.Force]))
            .OrderBy(tile => tile.CampaignMapTileId)];
    }

    private async Task<IReadOnlyCollection<Encounter>> DescribeAsync(
        AscendantEmpireContext context,
        GetOpenEncountersRequest request,
        IReadOnlyCollection<SharedTile> sharedTiles,
        CancellationToken cancelToken)
    {
        int[] tileIds = [.. sharedTiles.Select(tile => tile.CampaignMapTileId)];

        var coordinatesByTileId = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == request.GameId && tileIds.Contains(tile.CampaignMapId))
            .Select(tile => new { tile.CampaignMapId, tile.XCoord, tile.YCoord })
            .ToDictionaryAsync(tile => tile.CampaignMapId, cancelToken);

        IReadOnlySet<int> unmetPlayerIds = await relationshipReader.GetUnmetPlayerIdsAsync(context, request.GameId, request.PlayerId, cancelToken);

        IReadOnlyCollection<PlayerSpottedForce> sightingsOfPlayer = await spottedForceReader.GetSpottedRowsAsync(
            context,
            request.GameId,
            [.. sharedTiles.SelectMany(tile => tile.SpottedEnemies).Select(enemy => enemy.PlayerId).Distinct()],
            [.. sharedTiles.SelectMany(tile => tile.OwnUnits).Select(own => own.Force).Distinct()],
            cancelToken);

        HashSet<(int PlayerId, ForceKey Force)> spottedByEnemy = [.. sightingsOfPlayer.Select(row => (row.PlayerId, SpottedForceReader.KeyOf(row)))];

        return [.. sharedTiles.Select(tile =>
        {
            int[] enemyPlayerIds = [.. tile.SpottedEnemies.Select(enemy => enemy.PlayerId).Distinct().Order()];
            bool isSpottedByEnemy = enemyPlayerIds.Any(enemyPlayerId => tile.OwnUnits.Any(own => spottedByEnemy.Contains((enemyPlayerId, own.Force))));

            return new Encounter
            {
                CampaignMapTileId = tile.CampaignMapTileId,
                XCoord = coordinatesByTileId[tile.CampaignMapTileId].XCoord,
                YCoord = coordinatesByTileId[tile.CampaignMapTileId].YCoord,
                OwnUnitInstanceIds = [.. tile.OwnUnits.Select(own => own.Id)],
                AttackingUnitInstanceIds = [.. tile.OwnUnits.Where(own => !own.IsBuilding).Select(own => own.Id)],
                EnemyPlayerIds = enemyPlayerIds,
                IsSpottedByEnemy = isSpottedByEnemy,
                Options = EncounterRules.GetOptions(hasUnmetPeople: enemyPlayerIds.Any(unmetPlayerIds.Contains), isSpottedByEnemy)
            };
        })];
    }

    private sealed record TileUnit(int Id, int? CommandId, int PlayerId, int CampaignMapTileId, bool IsBuilding)
    {
        public ForceKey Force => ForceKey.Of(Id, CommandId);
    }

    private sealed record SharedTile(int CampaignMapTileId, IReadOnlyCollection<TileUnit> OwnUnits, IReadOnlyCollection<TileUnit> SpottedEnemies);
}
