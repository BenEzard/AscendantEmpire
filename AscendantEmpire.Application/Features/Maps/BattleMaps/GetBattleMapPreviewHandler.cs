using System.Globalization;

using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Application.Options;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps;

/// <summary>
/// Generates the Battle Map a gallery map's tile would have in a game with the given seed and size, without saving it.
/// </summary>
public record GetBattleMapPreviewRequest(int CampaignMapGalleryIndexId, int X, int Y, long Seed, int Size) : IRequest<ServiceResult<DTBattleMapPreview>>;

internal sealed class GetBattleMapPreviewHandler(
    ILogger<GetBattleMapPreviewHandler> logger,
    AscendantEmpireContext context,
    IOptions<GameSettings> gameSettings
) : IRequestHandler<GetBattleMapPreviewRequest, ServiceResult<DTBattleMapPreview>>
{
    public async Task<ServiceResult<DTBattleMapPreview>> Handle(GetBattleMapPreviewRequest request, CancellationToken cancellationToken)
    {
        List<string> sizeErrors = [.. gameSettings.Value.BattleMapSettings.GetSizeErrors(request.Size, nameof(request.Size))];

        if (sizeErrors.Count > 0)
        {
            return ServiceResult<DTBattleMapPreview>.Fail(sizeErrors);
        }

        CampaignMapGalleryIndex? index = await context.CampaignMapGalleryIndex
            .AsNoTracking()
            .FirstOrDefaultAsync(map => map.Id == request.CampaignMapGalleryIndexId, cancellationToken);

        if (index is null || request.X < 0 || request.X >= index.Width || request.Y < 0 || request.Y >= index.Height)
        {
            logger.LogWarning(
                "No Campaign Map tile to preview at ({X}, {Y}) of Campaign Map Gallery Index Id {CampaignMapGalleryIndexId}.",
                request.X,
                request.Y,
                request.CampaignMapGalleryIndexId);

            return ServiceResult<DTBattleMapPreview>.NotFound(index is null ? "Campaign Map not found." : "That tile is not on this Campaign Map.");
        }

        CampaignNeighbourhood neighbourhood = await LoadNeighbourhoodAsync(index, new Coord(request.X, request.Y), cancellationToken);
        long seed = BattleMapSeed.Combine(BattleMapSeed.ReadCampaignMapSeed(index.PropertiesJson), request.Seed);

        BattleMapGenerator.BattleMapData data = BattleMapGenerator.Generate(seed, request.Size, neighbourhood);

        DTBattleMapPreviewTile[] tiles =
        [
            .. data.Altitudes.Select((altitude, position) => new DTBattleMapPreviewTile(
                X: position % request.Size,
                Y: position / request.Size,
                AltitudeLevel: (int)altitude,
                BiomeTypeId: data.Biomes[position],
                BattleMapBiomeTypeId: data.BattleMapBiomes[position]))
        ];

        return ServiceResult<DTBattleMapPreview>.Succeed(new DTBattleMapPreview(request.Size, request.Seed.ToString(CultureInfo.InvariantCulture), tiles));
    }

    private async Task<CampaignNeighbourhood> LoadNeighbourhoodAsync(CampaignMapGalleryIndex index, Coord centre, CancellationToken cancellationToken)
    {
        CampaignMapGeometry geometry = new(
            CampaignMapOffsetId: index.CampaignMapOffsetId,
            Width: index.Width,
            Height: index.Height,
            WrapsHorizontally: index.HorizontalWrap,
            WrapsVertically: index.VerticalWrap);

        IReadOnlyCollection<Coord> coords = CampaignNeighbourhood.GetCoordsToLoad(centre, geometry, CampaignNeighbourhood.TERRAIN_REACH);
        int[] columns = [.. coords.Select(coord => coord.X).Distinct()];
        int[] rows = [.. coords.Select(coord => coord.Y).Distinct()];

        Dictionary<Coord, CampaignLandscapeTile> tilesByCoord = await context.CampaignMapGallery
            .AsNoTracking()
            .Where(tile => tile.CampaignMapGalleryIndexId == index.Id && columns.Contains(tile.XCoord) && rows.Contains(tile.YCoord))
            .Select(tile => new { tile.XCoord, tile.YCoord, tile.BiomeTypeId, tile.CampaignMapGeographyTypeId, tile.SouthRiver, tile.EastRiver })
            .ToDictionaryAsync(
                tile => new Coord(tile.XCoord, tile.YCoord),
                tile => new CampaignLandscapeTile(tile.BiomeTypeId, tile.CampaignMapGeographyTypeId, tile.SouthRiver, tile.EastRiver),
                cancellationToken);

        return new CampaignNeighbourhood(centre, geometry, tilesByCoord);
    }
}
