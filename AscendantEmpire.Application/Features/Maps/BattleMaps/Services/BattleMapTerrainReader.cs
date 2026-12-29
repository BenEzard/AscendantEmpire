using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Services;

/// <inheritdoc cref="IBattleMapTerrainReader"/>
internal sealed class BattleMapTerrainReader(ILogger<BattleMapTerrainReader> logger, IBattleMapTreeReader treeReader) : IBattleMapTerrainReader
{
    /// <inheritdoc />
    public async Task<ServiceResult<BattleMapTerrain>> GetAsync(AscendantEmpireContext context, int gameId, int x, int y, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var map = await context.BattleMapIndex
            .AsNoTracking()
            .Where(index => index.GenerationStatus == MapCreationStatus.Complete
                && index.CampaignMap!.GameId == gameId
                && index.CampaignMap.XCoord == x
                && index.CampaignMap.YCoord == y)
            .Select(index => new { index.Id, index.CampaignMapId })
            .FirstOrDefaultAsync(cancelToken);

        if (map is null)
        {
            return ServiceResult<BattleMapTerrain>.NotFound(BattleMapTerrain.NOT_FOUND_MESSAGE);
        }

        int size = await context.GameIndex.AsNoTracking().Where(game => game.Id == gameId).Select(game => game.BattleMapSize).SingleAsync(cancelToken);

        var rows = await context.BattleMap
            .AsNoTracking()
            .Where(tile => tile.BattleMapIndexId == map.Id)
            .OrderBy(tile => tile.YCoord)
            .ThenBy(tile => tile.XCoord)
            .Select(tile => new { tile.Id, tile.XCoord, tile.YCoord, tile.BiomeTypeId, tile.BattleMapBiomeTypeId, tile.AltitudeLevel })
            .ToListAsync(cancelToken);

        if (rows.Count != size * size)
        {
            logger.LogError(
                "Battle Map Index Id {BattleMapIndexId} of Game Id {GameId} has {TileCount} tile(s) where its size of {BattleMapSize} calls for {ExpectedTileCount}, so it cannot be shown.",
                map.Id,
                gameId,
                rows.Count,
                size,
                size * size);

            return ServiceResult<BattleMapTerrain>.NotFound(BattleMapTerrain.NOT_FOUND_MESSAGE);
        }

        ServiceResult<IReadOnlyList<bool>> treesResult = await treeReader.GetTreesAsync(
            context,
            gameId,
            map.CampaignMapId,
            [.. rows.Select(row => row.BiomeTypeId)],
            [.. rows.Select(row => row.BattleMapBiomeTypeId)],
            cancelToken);

        // The map exists by now, so whatever the tree reader could not find is a fault rather than a missing map.
        if (treesResult.HasSucceeded == false)
        {
            return ServiceResult<BattleMapTerrain>.Fail(treesResult.Errors.Prepend("The battle map's trees could not be worked out."));
        }

        IReadOnlyList<bool> trees = treesResult.SuccessValue!;

        return ServiceResult<BattleMapTerrain>.Succeed(new BattleMapTerrain(
            map.CampaignMapId,
            map.Id,
            Tiles: [.. rows.Select((row, position) => new BattleMapTerrainTile(row.Id, row.XCoord, row.YCoord, row.BiomeTypeId, row.BattleMapBiomeTypeId, row.AltitudeLevel, trees[position]))],
            Grid: new BattleSightGrid(size, Altitudes: [.. rows.Select(row => row.AltitudeLevel)], trees)));
    }

    /// <inheritdoc />
    public async Task<ServiceResult<BattleMapTerrain>> GetForBattleAsync(AscendantEmpireContext context, Battle battle, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(battle);

        var campaignTile = await context.CampaignMaps
            .Where(tile => tile.CampaignMapId == battle.CampaignMapTileId)
            .Select(tile => new { tile.XCoord, tile.YCoord })
            .SingleOrDefaultAsync(cancelToken);

        if (campaignTile is null)
        {
            logger.LogError("Campaign Map Tile Id {CampaignMapTileId} of Battle Id {BattleId} was not found, so its terrain could not be read.", battle.CampaignMapTileId, battle.Id);

            return ServiceResult<BattleMapTerrain>.NotFound(BattleMapTerrain.NOT_FOUND_MESSAGE);
        }

        ServiceResult<BattleMapTerrain> terrainResult = await GetAsync(context, battle.GameId, campaignTile.XCoord, campaignTile.YCoord, cancelToken);

        if (terrainResult.HasSucceeded == false)
        {
            logger.LogError("The terrain of Battle Id {BattleId} could not be read: {Reasons}", battle.Id, string.Join("; ", terrainResult.Errors));
        }

        return terrainResult;
    }
}
