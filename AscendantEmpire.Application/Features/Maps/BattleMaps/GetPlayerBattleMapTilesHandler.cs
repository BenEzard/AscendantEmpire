using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps;

/// <summary>
/// Lists the campaign tiles whose battle map the Player can open: every one they have fought on.
/// </summary>
public record GetPlayerBattleMapTilesRequest(int GameId, int PlayerId) : IRequest<ServiceResult<PlayerBattleMapTiles>>;

internal sealed class GetPlayerBattleMapTilesHandler(IDbContextFactory<AscendantEmpireContext> dbFactory)
    : IRequestHandler<GetPlayerBattleMapTilesRequest, ServiceResult<PlayerBattleMapTiles>>
{
    public async Task<ServiceResult<PlayerBattleMapTiles>> Handle(GetPlayerBattleMapTilesRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Narrowed to a handful of maps first: the Player has a row for every tile of each one.
        int[] battleMapIndexIds = await context.PlayerBattleMaps
            .Where(view => view.PlayerId == request.PlayerId && view.GameId == request.GameId)
            .Select(view => view.BattleMapIndexId)
            .Distinct()
            .ToArrayAsync(cancelToken);

        var tiles = await context.BattleMapIndex
            .Where(index => battleMapIndexIds.Contains(index.Id) && index.GenerationStatus == MapCreationStatus.Complete)
            .OrderBy(index => index.CampaignMap!.YCoord)
            .ThenBy(index => index.CampaignMap!.XCoord)
            .Select(index => new { index.CampaignMap!.XCoord, index.CampaignMap.YCoord })
            .ToListAsync(cancelToken);

        return ServiceResult<PlayerBattleMapTiles>.Succeed(new PlayerBattleMapTiles { Tiles = [.. tiles.Select(tile => new Coord(tile.XCoord, tile.YCoord))] });
    }
}
