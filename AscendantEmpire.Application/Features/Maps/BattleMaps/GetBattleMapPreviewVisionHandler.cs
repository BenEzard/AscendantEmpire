using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Application.Options;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.MapGallery.GetBattleMapPreviewVision;

using Microsoft.Extensions.Options;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps;

/// <summary>
/// Works out what a Unit of the given Sight would see from one tile of a previewed Battle Map. Saves nothing.
/// </summary>
/// <remarks>
/// Trees are left out, as they are from the preview: how much timber a tile has is only decided when a game is created.
/// </remarks>
/// <param name="X">The campaign tile's column.</param>
/// <param name="Y">The campaign tile's row.</param>
/// <param name="BattleX">The column of the battle tile to look from.</param>
/// <param name="BattleY">The row of the battle tile to look from.</param>
/// <param name="Sight">In whole points, as a player reads it, rather than as it is stored.</param>
public record GetBattleMapPreviewVisionRequest(int CampaignMapGalleryIndexId, int X, int Y, long Seed, int Size, int BattleX, int BattleY, decimal Sight)
    : IRequest<ServiceResult<BattleMapPreviewVision>>;

internal sealed class GetBattleMapPreviewVisionHandler(
    IMediator mediator,
    IOptions<GameSettings> gameSettings
) : IRequestHandler<GetBattleMapPreviewVisionRequest, ServiceResult<BattleMapPreviewVision>>
{
    public async Task<ServiceResult<BattleMapPreviewVision>> Handle(GetBattleMapPreviewVisionRequest request, CancellationToken cancelToken)
    {
        if (request.Sight is < 0 or > BattleFieldOfView.MAXIMUM_CHECKED_SIGHT)
        {
            return ServiceResult<BattleMapPreviewVision>.Fail($"Sight must be between 0 and {BattleFieldOfView.MAXIMUM_CHECKED_SIGHT}.");
        }

        if (request.BattleX < 0 || request.BattleX >= request.Size || request.BattleY < 0 || request.BattleY >= request.Size)
        {
            return ServiceResult<BattleMapPreviewVision>.Fail("That tile is not on this battle map.");
        }

        ServiceResult<DTBattleMapPreview> previewResult = await mediator.Send(
            new GetBattleMapPreviewRequest(request.CampaignMapGalleryIndexId, request.X, request.Y, request.Seed, request.Size),
            cancelToken);

        if (previewResult.HasSucceeded == false)
        {
            return previewResult.StatusCode == ServiceResultStatus.NotFound
                ? ServiceResult<BattleMapPreviewVision>.NotFound(previewResult.Errors)
                : ServiceResult<BattleMapPreviewVision>.Fail(previewResult.Errors);
        }

        IReadOnlyList<DTBattleMapPreviewTile> tiles = previewResult.SuccessValue!.Tiles;
        BattleSightGrid grid = new(request.Size, Altitudes: [.. tiles.Select(tile => tile.AltitudeLevel)], Trees: new bool[tiles.Count]);

        int viewer = (request.BattleY * request.Size) + request.BattleX;
        int range = BattleFieldOfView.GetRange(
            ScaledAmount.FromDecimal(request.Sight).RawValue,
            gameSettings.Value.BattleMapSettings.BattlefieldSightMultiplier,
            grid.Altitudes[viewer]);

        return ServiceResult<BattleMapPreviewVision>.Succeed(new BattleMapPreviewVision
        {
            SeenTiles = [.. BattleFieldOfView.GetSeenPositions(grid, viewer, range).Select(position => new Coord(tiles[position].X, tiles[position].Y))]
        });
    }
}
