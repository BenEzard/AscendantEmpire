using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.MapGallery.Handlers;

/// <summary>
/// Gets a gallery map's preview images, rendering and storing them first when the stored ones are missing or out of date.
/// </summary>
public record EnsureCampaignMapPreviewRequest(int CampaignMapGalleryIndexId) : IRequest<ServiceResult<CampaignMapPreviewImages>>;

public record CampaignMapPreviewImages(byte[] GeographyPng, byte[] BiomePng, DateTime RenderedAtUtc, int PreviewVersion);

/// <remarks>
/// <para>
/// The stored preview is a cache keyed on <see cref="CampaignMapGalleryIndex.PreviewVersion"/> and <see cref="MapPreviewRenderer.RENDERER_VERSION"/>. Edits only
/// bump the version, because the editor posts one request per brush stroke; the first view afterwards pays for the render.
/// </para>
/// <para>
/// Works on its own context, so a failed save leaves nothing behind in a caller's change tracker.
/// </para>
/// </remarks>
internal sealed class EnsureCampaignMapPreviewHandler(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ILogger<EnsureCampaignMapPreviewHandler> logger
) : IRequestHandler<EnsureCampaignMapPreviewRequest, ServiceResult<CampaignMapPreviewImages>>
{
    public async Task<ServiceResult<CampaignMapPreviewImages>> Handle(EnsureCampaignMapPreviewRequest request, CancellationToken cancellationToken)
    {
        int mapId = request.CampaignMapGalleryIndexId;

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Read before the tiles, so an edit landing during the render leaves the stored preview stale rather than wrongly current.
        var map = await context.CampaignMapGalleryIndex
            .AsNoTracking()
            .Where(index => index.Id == mapId)
            .Select(index => new { index.Width, index.Height, index.CreationStatus, index.PreviewVersion })
            .SingleOrDefaultAsync(cancellationToken);

        if (map is null)
        {
            return ServiceResult<CampaignMapPreviewImages>.NotFound("Map Gallery entry not found.");
        }

        if (map.CreationStatus != MapCreationStatus.Complete)
        {
            return ServiceResult<CampaignMapPreviewImages>.NotFound($"This map has no preview because its creation status is {map.CreationStatus}.");
        }

        CampaignMapPreview? stored = await context.CampaignMapPreview
            .AsNoTracking()
            .SingleOrDefaultAsync(preview => preview.CampaignMapGalleryIndexId == mapId, cancellationToken);

        if (stored is not null && stored.SourcePreviewVersion == map.PreviewVersion && stored.RendererVersion == MapPreviewRenderer.RENDERER_VERSION)
        {
            return ServiceResult<CampaignMapPreviewImages>.Succeed(ToImages(stored));
        }

        CampaignMapPreview rendered;

        try
        {
            (byte[] geographyPng, byte[] biomePng) = await RenderAsync(context, mapId, map.Width, map.Height, cancellationToken);

            rendered = new CampaignMapPreview
            {
                CampaignMapGalleryIndexId = mapId,
                GeographyPng = geographyPng,
                BiomePng = biomePng,
                RenderedAtUtc = DateTime.UtcNow,
                SourcePreviewVersion = map.PreviewVersion,
                RendererVersion = MapPreviewRenderer.RENDERER_VERSION
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not render the preview of gallery map {CampaignMapGalleryIndexId}.", mapId);
            return ServiceResult<CampaignMapPreviewImages>.InternalServerError("The map preview could not be rendered.");
        }

        await StoreAsync(context, rendered, cancellationToken);

        return ServiceResult<CampaignMapPreviewImages>.Succeed(ToImages(rendered));
    }

    private static async Task<(byte[] GeographyPng, byte[] BiomePng)> RenderAsync(AscendantEmpireContext context, int mapId, int width, int height, CancellationToken cancellationToken)
    {
        var tiles = await context.CampaignMapGallery
            .AsNoTracking()
            .Where(tile => tile.CampaignMapGalleryIndexId == mapId)
            .Select(tile => new { tile.XCoord, tile.YCoord, tile.CampaignMapGeographyTypeId, tile.BiomeTypeId, tile.SouthRiver, tile.EastRiver })
            .ToListAsync(cancellationToken);

        // The renderer expects row-major arrays: y * width + x.
        var geography = new CampaignMapGeographyType[width * height];
        var biomes = new BiomeType[width * height];
        var southRivers = new RiverWidth[width * height];
        var eastRivers = new RiverWidth[width * height];

        foreach (var tile in tiles)
        {
            int position = tile.YCoord * width + tile.XCoord;
            geography[position] = tile.CampaignMapGeographyTypeId;
            biomes[position] = tile.BiomeTypeId;
            southRivers[position] = tile.SouthRiver;
            eastRivers[position] = tile.EastRiver;
        }

        return MapPreviewRenderer.Render(geography, biomes, width, height, southRivers, eastRivers);
    }

    /// <summary>
    /// Stores a rendered preview, unless a newer one was stored while it was being drawn.
    /// </summary>
    /// <remarks>
    /// A failed save is logged and swallowed. It means another request stored the map's first preview at the same moment, or the map was just deleted, and the
    /// caller's images are good either way.
    /// </remarks>
    private async Task StoreAsync(AscendantEmpireContext context, CampaignMapPreview rendered, CancellationToken cancellationToken)
    {
        CampaignMapPreview? existing = await context.CampaignMapPreview
            .SingleOrDefaultAsync(preview => preview.CampaignMapGalleryIndexId == rendered.CampaignMapGalleryIndexId, cancellationToken);

        if (existing is null)
        {
            context.CampaignMapPreview.Add(rendered);
        }
        else if (existing.SourcePreviewVersion <= rendered.SourcePreviewVersion)
        {
            context.Entry(existing).CurrentValues.SetValues(rendered);
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "The preview of gallery map {CampaignMapGalleryIndexId} was rendered but could not be stored.", rendered.CampaignMapGalleryIndexId);
        }
    }

    private static CampaignMapPreviewImages ToImages(CampaignMapPreview preview)
    {
        return new CampaignMapPreviewImages(preview.GeographyPng, preview.BiomePng, preview.RenderedAtUtc, preview.SourcePreviewVersion);
    }
}
