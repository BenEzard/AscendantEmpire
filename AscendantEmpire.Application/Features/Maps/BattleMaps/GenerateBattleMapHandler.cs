using System.Data;

using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps;

/// <summary>
/// Lazily generates a BattleMap for a specific campaign tile within a specific game.
///
/// Called the first time a battle is triggered on a given campaign tile.  If the
/// BattleMap already exists in the database, the handler returns its index Id
/// immediately without regenerating.
///
/// The generated tiles are stored in:
///   battle.BattleMapIndex — one row describing this BattleMap (FK to game.CampaignMap)
///   battle.BattleMap      — one row per battle tile (BattleMapSize × BattleMapSize)
///
/// Terrain comes from one landscape covering the whole campaign map, so neighbouring
/// BattleMaps meet exactly.  Its seed includes GameIndex.GenerationSeed, so two games on
/// the same campaign map are fought over different land.
/// </summary>
public record GenerateBattleMapRequest(
    int GameId,
    int CampaignMapId
) : IRequest<ServiceResult<int>>;

internal sealed class GenerateBattleMapHandler(
    ILogger<GenerateBattleMapHandler> logger,
    AscendantEmpireContext context
) : IRequestHandler<GenerateBattleMapRequest, ServiceResult<int>>
{
    public async Task<ServiceResult<int>> Handle(GenerateBattleMapRequest request, CancellationToken cancellationToken)
    {
        BattleMapIndex? existing = await context.BattleMapIndex
            .AsNoTracking()
            .FirstOrDefaultAsync(
                bmi => bmi.CampaignMapId == request.CampaignMapId,
                cancellationToken);

        if (existing is not null)
        {
            if (existing.GenerationStatus == MapCreationStatus.Complete)
            {
                return ServiceResult<int>.Succeed(existing.Id);
            }

            // An unfinished row is what a generation that failed part-way leaves behind: the index row is inserted as Creating before its tiles are written, and only marked Complete
            // after. Left in place it would make every later attempt collide with the unique index on CampaignMapId, so the tile could never have a battle map at all. Its tiles go
            // first (they may have been written before the Complete update failed), then the row, and the map is generated afresh below.
            //
            // This assumes nothing else is generating the same tile at this moment. Battles only start on the moving player's own step, so two generations of one tile at once is
            // not something play can produce today.
            logger.LogWarning(
                "Battle Map Index Id {BattleMapIndexId} for Campaign Map Id {CampaignMapId} in game {GameId} was left {GenerationStatus}; clearing it and generating again.",
                existing.Id,
                request.CampaignMapId,
                request.GameId,
                existing.GenerationStatus);

            await context.BattleMap
                .Where(tile => tile.BattleMapIndexId == existing.Id)
                .ExecuteDeleteAsync(cancellationToken);

            await context.BattleMapIndex
                .Where(index => index.Id == existing.Id)
                .ExecuteDeleteAsync(cancellationToken);
        }

        GameIndex? gameIndex = await context.GameIndex
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == request.GameId, cancellationToken);

        if (gameIndex is null)
        {
            return ServiceResult<int>.Fail($"GameIndex {request.GameId} not found.");
        }

        CampaignMap? tile = await context.CampaignMaps
            .AsNoTracking()
            .FirstOrDefaultAsync(
                cm => cm.CampaignMapId == request.CampaignMapId && cm.GameId == request.GameId,
                cancellationToken);

        if (tile is null)
        {
            return ServiceResult<int>.Fail($"CampaignMap {request.CampaignMapId} not found for game {request.GameId}.");
        }

        // Required for the campaign map's own seed, which lives nowhere else. The map dimensions are deliberately not taken from here: one
        // gallery row is shared by every game copied from it and can be edited afterwards, so the game's own snapshot is what describes this game's map.
        CampaignMapGalleryIndex? campaignIndex = await context.CampaignMapGalleryIndex
            .AsNoTracking()
            .FirstOrDefaultAsync(cmi => cmi.Id == gameIndex.CampaignMapIndexId, cancellationToken);

        if (campaignIndex is null)
        {
            return ServiceResult<int>.Fail($"CampaignMapGalleryIndex {gameIndex.CampaignMapIndexId} not found.");
        }

        CampaignNeighbourhood neighbourhood = await LoadNeighbourhoodAsync(gameIndex, new Coord(tile.XCoord, tile.YCoord), cancellationToken);
        long seed = BattleMapSeed.Combine(campaignIndex.PropertiesJson, gameIndex.GenerationSeed);

        BattleMapGenerator.BattleMapData data = BattleMapGenerator.Generate(seed, gameIndex.BattleMapSize, neighbourhood);

        int battleMapIndexId = await InsertBattleMapIndexAsync(request.CampaignMapId, cancellationToken);

        // Reserving the id range and writing the tiles happen together, inside one transaction, so the range cannot be handed out twice.
        int tileStartId = await BulkInsertBattleTilesAsync(battleMapIndexId, gameIndex.BattleMapSize, data, cancellationToken);

        await context.BattleMapIndex
            .Where(bmi => bmi.Id == battleMapIndexId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(bmi => bmi.GenerationStatus, MapCreationStatus.Complete)
                .SetProperty(bmi => bmi.Status, "Generation complete")
                .SetProperty(bmi => bmi.BattleMapOffsetId, tileStartId),
                cancellationToken);

        return ServiceResult<int>.Succeed(battleMapIndexId);
    }

    /// <summary>
    /// Loads a campaign tile and the tiles around it from the game's own map, which is what the Battle Map's terrain is shaped by.
    /// </summary>
    private async Task<CampaignNeighbourhood> LoadNeighbourhoodAsync(GameIndex gameIndex, Coord centre, CancellationToken cancellationToken)
    {
        CampaignMapGeometry geometry = new(
            CampaignMapOffsetId: gameIndex.CampaignMapOffsetId,
            Width: gameIndex.MapWidth,
            Height: gameIndex.MapHeight,
            WrapsHorizontally: gameIndex.HorizontalWrap,
            WrapsVertically: gameIndex.VerticalWrap);

        IReadOnlyCollection<Coord> coords = CampaignNeighbourhood.GetCoordsToLoad(centre, geometry, CampaignNeighbourhood.TERRAIN_REACH);
        int[] columns = [.. coords.Select(coord => coord.X).Distinct()];
        int[] rows = [.. coords.Select(coord => coord.Y).Distinct()];

        Dictionary<Coord, CampaignLandscapeTile> tilesByCoord = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == gameIndex.Id && columns.Contains(tile.XCoord) && rows.Contains(tile.YCoord))
            .Select(tile => new { tile.XCoord, tile.YCoord, tile.BiomeTypeId, tile.CampaignMapGeographyTypeId, tile.SouthRiver, tile.EastRiver })
            .ToDictionaryAsync(
                tile => new Coord(tile.XCoord, tile.YCoord),
                tile => new CampaignLandscapeTile(tile.BiomeTypeId, tile.CampaignMapGeographyTypeId, tile.SouthRiver, tile.EastRiver),
                cancellationToken);

        return new CampaignNeighbourhood(centre, geometry, tilesByCoord);
    }

    /// <summary>
    /// Inserts a BattleMapIndex row with status Creating and returns its Id.
    /// Uses an explicit save so the row exists before tiles are bulk-inserted.
    /// </summary>
    private async Task<int> InsertBattleMapIndexAsync(
        int               campaignMapId,
        CancellationToken cancellationToken)
    {
        var indexRow = new BattleMapIndex
        {
            CampaignMapId    = campaignMapId,
            GenerationStatus = MapCreationStatus.Creating,
            Status           = "Generation in progress",
            BattleMapOffsetId = 0,  // updated after tiles are inserted
        };

        context.BattleMapIndex.Add(indexRow);
        await context.SaveChangesAsync(cancellationToken);

        return indexRow.Id;
    }

    /// <summary>
    /// Claims the next block of BattleMap tile ids, holding the table until the caller's transaction ends.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>battle.BattleMap.Id</c> is not an IDENTITY column: tile ids are positional, addressing tile (x, y) as <c>BattleMapOffsetId + (y * Size + x)</c>, so the
    /// application chooses them rather than the database. That makes reserving the range this handler is about to write the caller's problem.
    /// </para>
    /// <para>
    /// <c>TABLOCKX</c> with <c>HOLDLOCK</c> keeps the exclusive table lock for the life of the enclosing transaction, which is why the connection and transaction
    /// are passed in rather than opened here. Taken on its own connection with no transaction, as this used to be, the lock was released the moment the SELECT
    /// finished and two concurrent generations could read the same starting id and write overlapping tiles.
    /// </para>
    /// </remarks>
    private static async Task<int> ReserveTileIdRangeAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT ISNULL(
                (SELECT MAX(Id)
                 FROM [battle].[BattleMap] WITH (HOLDLOCK, TABLOCKX)),
                0) + 1
            """;

        await using var command = new SqlCommand(sql, connection, transaction);

        object result = await command.ExecuteScalarAsync(cancellationToken) ?? 1;

        return Convert.ToInt32(result);
    }

    /// <summary>
    /// Reserves this BattleMap's block of tile ids and bulk-inserts its tiles, in one transaction.
    /// </summary>
    /// <remarks>
    /// Tiles are written in (Y, X) order with ids assigned from the reserved start, which is what makes <c>BattleMapOffsetId + (y * Size + x)</c> address a tile.
    /// </remarks>
    /// <returns>The id of the first tile written, to be recorded as the BattleMap's offset.</returns>
    private async Task<int> BulkInsertBattleTilesAsync(int battleMapIndexId, int size, BattleMapGenerator.BattleMapData data, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(context.Database.GetConnectionString());
        await connection.OpenAsync(cancellationToken);

        // The reservation and the write share this transaction, so the exclusive table lock taken while reading the highest existing id is still held when the
        // tiles claiming that range are written. Splitting them across two connections, as this used to do, released the lock before a single row was inserted.
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        int startId = await ReserveTileIdRangeAsync(connection, transaction, cancellationToken);

        var table = new DataTable();
        table.Columns.Add("Id",               typeof(int));
        table.Columns.Add("BattleMapIndexId", typeof(int));
        table.Columns.Add("XCoord",           typeof(int));
        table.Columns.Add("YCoord",           typeof(int));
        table.Columns.Add("AltitudeLevel",    typeof(int));
        table.Columns.Add("BiomeTypeId",      typeof(int));
        table.Columns.Add("BattleMapBiomeTypeId", typeof(int));

        int id = startId;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int idx = y * size + x;
                table.Rows.Add(
                    id++,
                    battleMapIndexId,
                    x,
                    y,
                    (int)data.Altitudes[idx],
                    (int)data.Biomes[idx],
                    (int)data.BattleMapBiomes[idx]
                );
            }
        }

        using var bulkCopy = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock, transaction)
        {
            DestinationTableName = "[battle].[BattleMap]",
            BatchSize            = 10_000,
        };

        bulkCopy.ColumnMappings.Add("Id",               "Id");
        bulkCopy.ColumnMappings.Add("BattleMapIndexId", "BattleMapIndexId");
        bulkCopy.ColumnMappings.Add("XCoord",           "XCoord");
        bulkCopy.ColumnMappings.Add("YCoord",           "YCoord");
        bulkCopy.ColumnMappings.Add("AltitudeLevel",    "AltitudeLevel");
        bulkCopy.ColumnMappings.Add("BiomeTypeId",      "BiomeTypeId");
        bulkCopy.ColumnMappings.Add("BattleMapBiomeTypeId", "BattleMapBiomeTypeId");

        await bulkCopy.WriteToServerAsync(table, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return startId;
    }
}
