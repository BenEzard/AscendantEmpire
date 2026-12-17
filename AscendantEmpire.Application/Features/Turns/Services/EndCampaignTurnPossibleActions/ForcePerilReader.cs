using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;

/// <inheritdoc cref="IForcePerilReader" />
internal sealed class ForcePerilReader(
    ISightDataReader sightDataReader,
    ITileSupportEvaluator tileSupportEvaluator,
    ILogger<ForcePerilReader> logger) : IForcePerilReader
{
    public async Task<IReadOnlySet<int>> GetForcesInPerilAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Forces in a Battle are fighting rather than foraging, so they do not starve.
        var woundedForces = await context.UnitInstances
            .AsNoTracking()
            .Where(force => force.GameId == gameId && force.PlayerId == playerId)
            .Where(force => force.BattleMapTileId == null)
            .Where(force => force.HealthyCount == 0 && force.InjuredCount > 0)
            .Select(force => new { force.Id, force.CampaignMapTileId })
            .ToListAsync(cancelToken);

        if (woundedForces.Count == 0)
        {
            return new HashSet<int>();
        }

        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, gameId, cancelToken);

        if (geometry is null)
        {
            logger.LogWarning("Game Id {GameId} was not found while looking for Player Id {PlayerId}'s Forces in peril.", gameId, playerId);

            return new HashSet<int>();
        }

        IReadOnlyDictionary<(int X, int Y), SightTerrain> terrain = await sightDataReader.GetTerrainAsync(context, gameId, woundedForces.Select(force => force.CampaignMapTileId), cancelToken);

        ServiceResult<IReadOnlyDictionary<int, TileSupport?>> supportResult = await tileSupportEvaluator.EvaluateAsync(context, gameId, playerId, [.. terrain.Values], geometry, [], cancelToken);

        if (supportResult.HasSucceeded == false)
        {
            logger.LogWarning("Could not forecast the support of Player Id {PlayerId}'s wounded Forces in Game Id {GameId}, so none was reported in peril: {Errors}",
                playerId, gameId, string.Join("; ", supportResult.Errors));

            return new HashSet<int>();
        }

        return woundedForces
            .Where(force => supportResult.SuccessValue!.GetValueOrDefault(force.CampaignMapTileId) is { Level: TileSupportLevel.Insufficient or TileSupportLevel.Exhausted })
            .Select(force => force.Id)
            .ToHashSet();
    }
}
