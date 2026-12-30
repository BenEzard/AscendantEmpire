using System.IO.Compression;
using System.Text.Json;

using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapGallery.Classes.Export;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Application.Options;
using AscendantEmpire.BackendContracts.MapResources.GalleryPlacements;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AscendantEmpire.Application.Features.Maps.MapGallery.Executors;

/// <summary>
/// Executes <see cref="ProcessType.ExportGalleryMap"/> jobs.
/// </summary>
/// <remarks>
/// Builds a zipped JSON export of a campaign map, writes it to the configured temp directory, and records the file path on the <see cref="Processing"/> record 
/// so the API can stream it back to the caller.
/// </remarks>
internal sealed class MapExportExecutor(
    AscendantEmpireContext context,
    IOptions<ExportSettings> exportOptions,
    ILogger<MapExportExecutor> logger
) : IProcessExecutor
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true
    };

    public ProcessType ProcessType => ProcessType.ExportGalleryMap;

    public async Task ExecuteAsync(Processing processing, CancellationToken cancellationToken)
    {
        int processingId = processing.ProcessingId;
        logger.LogInformation("Starting map export for ProcessingId {ProcessingId}.", processingId);

        // Mark as in-progress so the UI can see it has started.
        processing.Status = ProcessingStatus.InProgress;
        processing.StartedAt = DateTime.UtcNow;
        processing.ProgressPercent = 5;
        await context.SaveChangesAsync(cancellationToken);

        try
        {
            int mapGalleryIndexId = ExtractMapGalleryIndexId(processing.MetadataJson);

            // Load the map index record.
            CampaignMapGalleryIndex? index = await context.CampaignMapGalleryIndex
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == mapGalleryIndexId, cancellationToken);

            if (index is null)
            {
                throw new InvalidOperationException($"CampaignMapGalleryIndex {mapGalleryIndexId} not found.");
            }

            await UpdateProgressAsync(processing, 20, cancellationToken);

            // Load all tiles for this map.
            List<CampaignMapGallery> tiles = await context.CampaignMapGallery
                .AsNoTracking()
                .Where(t => t.CampaignMapGalleryIndexId == mapGalleryIndexId)
                .ToListAsync(cancellationToken);

            await UpdateProgressAsync(processing, 40, cancellationToken);

            List<CampaignMapStartPosition> startPositions = await context.CampaignMapStartPositions
                .AsNoTracking()
                .Where(x => x.CampaignMapGalleryIndexId == mapGalleryIndexId)
                .OrderBy(x => x.YCoord)
                .ThenBy(x => x.XCoord)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            List<CampaignBiome> biomes = await context.CampaignBiomes
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            List<CampaignGeography> geographies = await context.CampaignGeographies
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            List<MapExportMapResource> mapResources = await LoadMapResourcesAsync(index, cancellationToken);

            await UpdateProgressAsync(processing, 60, cancellationToken);

            // Build the export document.
            MapExportDocument document = BuildDocument(index, tiles, biomes, geographies, startPositions, mapResources);

            await UpdateProgressAsync(processing, 80, cancellationToken);

            // Serialise and zip. Any rendered preview PNGs stored on the index are bundled alongside the JSON.
            string zipPath = BuildZipPath(index.MapName, processingId);
            await WriteZipAsync(document, index, zipPath, cancellationToken);

            await UpdateProgressAsync(processing, 95, cancellationToken);

            // Mark complete.
            processing.Status = ProcessingStatus.Complete;
            processing.ProgressPercent = 100;
            processing.CompletedAt = DateTime.UtcNow;
            processing.ResultReference = zipPath;
            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Map export complete for ProcessingId {ProcessingId}. File: {ZipPath}", processingId, zipPath);
        }
        catch (Exception ex)
        {
            string correlationId = UnexpectedError.CreateCorrelationId();
            logger.LogError(ex, "Map export failed for ProcessingId {ProcessingId}. Correlation id {CorrelationId}.", processingId, correlationId);

            processing.Status = ProcessingStatus.Failed;
            processing.CompletedAt = DateTime.UtcNow;
            processing.ErrorMessage = ProcessFailedException.GetRecordedError(ex, correlationId);

            // Use a non-cancellable token so the failure is persisted even during shutdown.
            await context.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// The map's MapResource placements, named by type code and scenario number rather than by id.
    /// </summary>
    private async Task<List<MapExportMapResource>> LoadMapResourcesAsync(CampaignMapGalleryIndex index, CancellationToken cancellationToken)
    {
        List<GalleryMapResource> placements = await GalleryMapResourceQueries.ReadAsync(context, index.Id, placementId: null, cancellationToken);

        Dictionary<int, string> codesByTypeId = await context.MapResourceTypes
            .ToDictionaryAsync(type => type.Id, type => type.Code, cancellationToken);

        return [.. placements.Select(placement => new MapExportMapResource
        {
            RelativeId = placement.YCoord * index.Width + placement.XCoord,
            Slot = placement.Slot,
            MapResourceTypeCode = codesByTypeId[placement.MapResourceTypeId],
            InitialQuantity = placement.InitialQuantity,
            DistributionScenarioNumber = placement.DistributionScenarioNumber
        })];
    }

    private static MapExportDocument BuildDocument(
        CampaignMapGalleryIndex index,
        IEnumerable<CampaignMapGallery> tiles,
        IEnumerable<CampaignBiome> biomes,
        IEnumerable<CampaignGeography> geographies,
        IEnumerable<CampaignMapStartPosition> startPositions,
        IReadOnlyList<MapExportMapResource> mapResources)
    {
        // Build tile list ordered by relativeId = Y * Width + X
        List<MapExportTile> exportTiles = [.. tiles
            .OrderBy(t => t.YCoord * index.Width + t.XCoord)
            .Select(t => new MapExportTile
            {
                RelativeId = t.YCoord * index.Width + t.XCoord,
                BiomeTypeId = t.BiomeTypeId,
                GeographyTypeId = t.CampaignMapGeographyTypeId
            })];

        List<MapExportBiome> exportBiomes = [.. biomes
            .OrderBy(b => b.BiomeTypeId)
            .Select(b => new MapExportBiome
            {
                BiomeTypeId = b.BiomeTypeId,
                Name = b.Name,
                MovementCost = b.MovementCost,
                DoesBlockSight = b.DoesBlockSight,
                IsWater = b.IsWater,
                IsTraversable = b.IsTraversable,
                RegenerationPercent = b.RegenerationPercent,
                IsPaintableOnCampaignMap = b.IsPaintableOnCampaignMap,
                MapEditorHtmlColor = b.MapEditorHtmlColor,
                CanBeElevated = b.CanBeElevated,
                // Base values are stored scaled; export them as the whole numbers seen in the UI.
                BaseForageValue = ScaledResourceValue.ToWhole(b.BaseForageValue),
                BaseHuntValue = ScaledResourceValue.ToWhole(b.BaseHuntValue),
                BaseFishValue = ScaledResourceValue.ToWhole(b.BaseFishValue),
                BaseRiverFishValue = ScaledResourceValue.ToWhole(b.BaseRiverFishValue),
                BaseFodderValue = ScaledResourceValue.ToWhole(b.BaseFodderValue),
                BaseBoneValue = ScaledResourceValue.ToWhole(b.BaseBoneValue),
                BaseWoodValue = ScaledResourceValue.ToWhole(b.BaseWoodValue),
                BaseStoneValue = ScaledResourceValue.ToWhole(b.BaseStoneValue)
            })];

        List<MapExportGeography> exportGeographies = [.. geographies
            .OrderBy(g => g.CampaignMapGeographyTypeId)
            .Select(g => new MapExportGeography
            {
                GeographyTypeId = g.CampaignMapGeographyTypeId,
                Name = g.Name,
                RelativeElevation = g.RelativeElevation,
                MovementCost = g.MovementCost,
                IsWater = g.IsWater,
                IsTraversable = g.IsTraversable,
                MapEditorIcon = g.MapEditorIcon,
                IsPaintableOnCampaignMap = g.IsPaintableOnCampaignMap
            })];

        List<MapExportStartPosition> exportStartPositions = [.. startPositions
            .OrderBy(x => x.YCoord)
            .ThenBy(x => x.XCoord)
            .ThenBy(x => x.Id)
            .Select(x => new MapExportStartPosition
            {
                XCoord = x.XCoord,
                YCoord = x.YCoord,
                DisplayName = x.DisplayName,
                LocationScore = x.LocationScore
            })];

        // Only the tiles that actually carry a river. On any real map that is a small minority of them, and a row of two Nones per
        // tile would bury the rivers in an export that is meant to be readable.
        List<MapExportRiverEdge> exportRivers = [.. tiles
            .Where(t => t.SouthRiver != RiverWidth.None || t.EastRiver != RiverWidth.None)
            .OrderBy(t => t.YCoord * index.Width + t.XCoord)
            .Select(t => new MapExportRiverEdge
            {
                RelativeId = t.YCoord * index.Width + t.XCoord,
                South = t.SouthRiver,
                East = t.EastRiver
            })];

        return new MapExportDocument
        {
            ExportedAt = DateTime.UtcNow,
            Map = new MapExportIndex
            {
                MapName = index.MapName,
                Description = index.Description,
                Width = index.Width,
                Height = index.Height,
                CreationEngine = index.CreationEngine,
                HorizontalWrap = index.HorizontalWrap,
                VerticalWrap = index.VerticalWrap,
                PropertiesJson = index.PropertiesJson,
                CampaignMapOffsetId = index.CampaignMapOffsetId
            },
            Tiles = exportTiles,
            Biomes = exportBiomes,
            Geographies = exportGeographies,
            StartPositions = exportStartPositions,
            Rivers = exportRivers,
            MapResources = mapResources
        };
    }

    private async Task WriteZipAsync(
        MapExportDocument document,
        CampaignMapGalleryIndex index,
        string zipPath,
        CancellationToken cancellationToken)
    {
        // Ensure directory exists.
        string? directory = Path.GetDirectoryName(zipPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(document, _jsonOptions);

        await using FileStream fileStream = new(zipPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using ZipArchive archive = new(fileStream, ZipArchiveMode.Create, leaveOpen: false);

        // Write the JSON document.
        ZipArchiveEntry entry = archive.CreateEntry("export.json", CompressionLevel.Optimal);
        await using (Stream entryStream = entry.Open())
        {
            await using StreamWriter writer = new(entryStream);
            await writer.WriteAsync(json.AsMemory(), cancellationToken);
        }

        // Bundle any rendered preview images that exist on disk. These are best-effort: a map that
        // predates preview rendering (or whose render failed) simply has no path / no file, and we skip it.
        await AddPreviewImageAsync(archive, index.GeographyMapPath, "geography.png", cancellationToken);
        await AddPreviewImageAsync(archive, index.BiomeMapPath, "biomes.png", cancellationToken);
    }

    /// <summary>
    /// Adds a single preview PNG to the archive under <paramref name="entryName"/> if its source path is set and the file exists on disk.
    /// </summary>
    /// <remarks>Missing previews are logged and skipped rather than failing the export.</remarks>
    private async Task AddPreviewImageAsync(
        ZipArchive archive,
        string? sourcePath,
        string entryName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return;
        }

        if (!File.Exists(sourcePath))
        {
            logger.LogWarning("Preview image {SourcePath} referenced by the map index was not found on disk; skipping.", sourcePath);
            return;
        }

        ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        await using Stream entryStream = entry.Open();
        await using FileStream sourceStream = new(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        await sourceStream.CopyToAsync(entryStream, cancellationToken);
    }

    private string BuildZipPath(string mapName, int processingId)
    {
        // Sanitise map name for use in a filename.
        string safeName = string.Concat(mapName.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-'));
        string fileName = $"export_{safeName}_{processingId}.zip";
        return Path.Combine(exportOptions.Value.TempDirectory, fileName);
    }

    /// <summary>
    /// Persists a progress percentage update to the Processing record.
    /// </summary>
    private async Task UpdateProgressAsync(
        Processing processing,
        byte percent,
        CancellationToken cancellationToken)
    {
        processing.ProgressPercent = percent;
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Reads the <c>mapGalleryIndexId</c> value from the Processing record's MetadataJson.
    /// </summary>
    private static int ExtractMapGalleryIndexId(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            throw new InvalidOperationException("Processing record is missing MetadataJson.");
        }

        using JsonDocument doc = JsonDocument.Parse(metadataJson);
        if (!doc.RootElement.TryGetProperty("mapGalleryIndexId", out JsonElement prop) ||
            !prop.TryGetInt32(out int id))
        {
            throw new InvalidOperationException("MetadataJson does not contain a valid 'mapGalleryIndexId' property.");
        }

        return id;
    }
}
