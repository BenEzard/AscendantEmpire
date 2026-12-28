using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Application.Options;
using AscendantEmpire.BackendContracts.CampaignMaps.GetBattleMapVision;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps;

/// <summary>
/// Shows a whole battle map, marked with what a Unit of the given Sight would see from one of its tiles. Saves nothing.
/// </summary>
/// <param name="X">The campaign tile's column.</param>
/// <param name="Y">The campaign tile's row.</param>
/// <param name="BattleX">The column of the battle tile to look from.</param>
/// <param name="BattleY">The row of the battle tile to look from.</param>
/// <param name="Sight">In whole points, as a player reads it, rather than as it is stored.</param>
public record GetBattleMapVisionRequest(int GameId, int X, int Y, int BattleX, int BattleY, decimal Sight) : IRequest<ServiceResult<BattleMapVision>>;

internal sealed class GetBattleMapVisionHandler(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IBattleMapTerrainReader terrainReader,
    IOptions<GameSettings> gameSettings
) : IRequestHandler<GetBattleMapVisionRequest, ServiceResult<BattleMapVision>>
{
    public async Task<ServiceResult<BattleMapVision>> Handle(GetBattleMapVisionRequest request, CancellationToken cancelToken)
    {
        if (request.Sight is < 0 or > BattleFieldOfView.MAXIMUM_CHECKED_SIGHT)
        {
            return ServiceResult<BattleMapVision>.Fail($"Sight must be between 0 and {BattleFieldOfView.MAXIMUM_CHECKED_SIGHT}.");
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        ServiceResult<BattleMapTerrain> terrainResult = await terrainReader.GetAsync(context, request.GameId, request.X, request.Y, cancelToken);

        if (terrainResult.HasSucceeded == false)
        {
            return terrainResult.StatusCode == ServiceResultStatus.NotFound
                ? ServiceResult<BattleMapVision>.NotFound(terrainResult.Errors)
                : ServiceResult<BattleMapVision>.Fail(terrainResult.Errors);
        }

        BattleMapTerrain terrain = terrainResult.SuccessValue!;
        int size = terrain.Grid.Size;

        if (request.BattleX < 0 || request.BattleX >= size || request.BattleY < 0 || request.BattleY >= size)
        {
            return ServiceResult<BattleMapVision>.Fail("That tile is not on this battle map.");
        }

        int viewer = (request.BattleY * size) + request.BattleX;
        int range = BattleFieldOfView.GetRange(
            ScaledAmount.FromDecimal(request.Sight).RawValue,
            gameSettings.Value.BattleMapSettings.BattlefieldSightMultiplier,
            terrain.Grid.Altitudes[viewer]);

        HashSet<int> watched = [.. BattleFieldOfView.GetSeenPositions(terrain.Grid, viewer, range)];

        return ServiceResult<BattleMapVision>.Succeed(new BattleMapVision
        {
            Size = size,
            Range = range,
            Tiles = [.. terrain.Tiles.Select((tile, position) => new BattleMapVisionTile
            {
                X = tile.X,
                Y = tile.Y,
                BiomeTypeId = tile.BiomeTypeId,
                BattleMapBiomeTypeId = tile.BattleMapBiomeTypeId,
                AltitudeLevel = tile.AltitudeLevel,
                HasTree = tile.HasTree,
                IsWatched = watched.Contains(position)
            })]
        });
    }
}
