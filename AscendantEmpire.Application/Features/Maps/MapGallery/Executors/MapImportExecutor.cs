using System.IO.Compression;
using System.Text.Json;

using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Validators;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.Geographies.Validators;
using AscendantEmpire.Application.Features.Maps.MapGallery.Classes;
using AscendantEmpire.Application.Features.Maps.MapGallery.Classes.Export;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Biomes;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.Geographies.AddCampaignMapGeography;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Maps.MapGallery.Executors;

/// <summary>
/// Executes <see cref="ProcessType.ImportGalleryMap"/> jobs — the inverse of <see cref="MapExportExecutor"/>.
/// </summary>
/// <remarks>
/// Reads the zipped <c>export.json</c> staged on disk by the import endpoint, ensures the referenced
/// biomes/geographies exist (inserting only the missing ones, and only once they satisfy the catalogue's
/// own validators), then inserts a brand-new map (index, tiles and start positions). Finally it enqueues
/// a <see cref="ProcessType.RenderCampaignMapPreview"/> job so
/// the preview PNGs are regenerated locally (the bundled previews are not portable across machines).
/// </remarks>
internal sealed class MapImportExecutor(
    AscendantEmpireContext context,
    IBackgroundProcessingChannel processingChannel,
    ILogger<MapImportExecutor> logger
) : IProcessExecutor
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        // The export writes PascalCase property names and numeric enums; be lenient on casing when reading back.
        PropertyNameCaseInsensitive = true
    };

    public ProcessType ProcessType => ProcessType.ImportGalleryMap;

    public async Task ExecuteAsync(Processing processing, CancellationToken cancellationToken)
    {
        int processingId = processing.ProcessingId;
        logger.LogInformation("Starting map import for ProcessingId {ProcessingId}.", processingId);

        // Mark as in-progress so the UI can see it has started.
        processing.Status = ProcessingStatus.InProgress;
        processing.StartedAt = DateTime.UtcNow;
        processing.ProgressPercent = 5;
        await context.SaveChangesAsync(cancellationToken);

        string zipPath = ExtractImportZipPath(processing.MetadataJson);

        try
        {
            // --- Read and parse the export document from the staged zip -------------------
            MapExportDocument document = ReadDocument(zipPath);

            // Judged before anything is written, so a refused archive leaves no rows and no half-built map behind.
            RejectUnsupportedFormatVersion(document);

            await UpdateProgressAsync(processing, 15, cancellationToken);

            // --- Reference data (only the ids this database has never seen are inserted) ---
            MapExportBiome[] missingBiomes = await FindMissingBiomesAsync(document, cancellationToken);
            MapExportGeography[] missingGeographies = await FindMissingGeographiesAsync(document, cancellationToken);

            // Judged before either insert, so a refused archive leaves no reference data behind.
            RejectInvalidReferenceData(missingBiomes, missingGeographies);

            await InsertBiomesAsync(missingBiomes, cancellationToken);
            await UpdateProgressAsync(processing, 30, cancellationToken);

            await InsertGeographiesAsync(missingGeographies, cancellationToken);
            await UpdateProgressAsync(processing, 45, cancellationToken);

            // --- Index --------------------------------------------------------------------
            CampaignMapGalleryIndex newIndex = await CreateIndexAsync(document, cancellationToken);
            await UpdateProgressAsync(processing, 60, cancellationToken);

            // --- Rivers (judged before any tile is written, so a bad document leaves no half-map behind) -----
            await ValidateRiversAsync(document, newIndex, cancellationToken);

            // --- Tiles --------------------------------------------------------------------
            await ImportTilesAsync(document, newIndex, cancellationToken);
            await UpdateProgressAsync(processing, 80, cancellationToken);

            List<string> warnings = await ImportMapResourcesAsync(document, newIndex, cancellationToken);
            await UpdateProgressAsync(processing, 90, cancellationToken);

            // --- Start positions ----------------------------------------------------------
            await ImportStartPositionsAsync(document, newIndex.Id, cancellationToken);
            await UpdateProgressAsync(processing, 95, cancellationToken);

            // --- Regenerate previews on this machine --------------------------------------
            await EnqueuePreviewRenderAsync(newIndex.Id, cancellationToken);

            // Mark complete. ResultReference carries the new gallery index id so the caller can navigate to it.
            processing.Status = ProcessingStatus.Complete;
            processing.ProgressPercent = 100;
            processing.CompletedAt = DateTime.UtcNow;
            processing.ResultReference = newIndex.Id.ToString();
            processing.Warnings = warnings.Count == 0 ? null : warnings;
            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "Map import complete for ProcessingId {ProcessingId}. New CampaignMapGalleryIndex {IndexId} ('{MapName}').",
                processingId, newIndex.Id, newIndex.MapName);
        }
        catch (Exception ex)
        {
            string correlationId = UnexpectedError.CreateCorrelationId();
            logger.LogError(ex, "Map import failed for ProcessingId {ProcessingId}. Correlation id {CorrelationId}.", processingId, correlationId);

            processing.Status = ProcessingStatus.Failed;
            processing.CompletedAt = DateTime.UtcNow;
            processing.ErrorMessage = ProcessFailedException.GetRecordedError(ex, correlationId);

            // Use a non-cancellable token so the failure is persisted even during shutdown.
            await context.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            // The staged upload is no longer needed once the job has finished (success or failure).
            TryDeleteStagedZip(zipPath);
        }
    }

    /// <summary>
    /// Throws when the archive is older than the importer can read correctly.
    /// </summary>
    private static void RejectUnsupportedFormatVersion(MapExportDocument document)
    {
        bool parsed = Version.TryParse(document.FormatVersion, out Version? found);

        if (parsed == false || found < Version.Parse(MapExportDocument.MINIMUM_SUPPORTED_FORMAT_VERSION))
        {
            throw new ProcessFailedException(
                $"This map archive is format version '{document.FormatVersion}', and the importer needs "
                + $"{MapExportDocument.MINIMUM_SUPPORTED_FORMAT_VERSION} or later. Re-export the map from a current build and import that instead.");
        }
    }

    /// <summary>
    /// Opens the staged zip and deserialises the <c>export.json</c> entry into a <see cref="MapExportDocument"/>.
    /// </summary>
    private static MapExportDocument ReadDocument(string zipPath)
    {
        try
        {
            using ZipArchive archive = ZipFile.OpenRead(zipPath);

            ZipArchiveEntry? entry = archive.GetEntry("export.json");
            if (entry is null)
            {
                throw new ProcessFailedException("The import zip does not contain an 'export.json' entry.");
            }

            using Stream entryStream = entry.Open();
            MapExportDocument? document = JsonSerializer.Deserialize<MapExportDocument>(entryStream, _jsonOptions);

            if (document is null)
            {
                throw new ProcessFailedException("The import zip's 'export.json' could not be parsed.");
            }

            return document;
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            throw new ProcessFailedException("The uploaded file is not a readable map export.", ex);
        }
    }

    /// <summary>
    /// The archive's biomes whose ids this database has never seen, which are the only ones an import inserts.
    /// </summary>
    /// <remarks>
    /// Existing biomes are left untouched — other maps depend on that shared reference data, so a document claiming something different about one does not
    /// change what it is here.
    /// </remarks>
    private async Task<MapExportBiome[]> FindMissingBiomesAsync(MapExportDocument document, CancellationToken cancellationToken)
    {
        if (document.Biomes.Count == 0)
        {
            return [];
        }

        HashSet<BiomeType> existingBiomeIds = await context.CampaignBiomes
            .Select(biome => biome.BiomeTypeId)
            .ToHashSetAsync(cancellationToken);

        return [.. document.Biomes.Where(biome => existingBiomeIds.Contains(biome.BiomeTypeId) == false)];
    }

    /// <summary>
    /// The archive's geographies whose ids this database has never seen, which are the only ones an import inserts.
    /// </summary>
    private async Task<MapExportGeography[]> FindMissingGeographiesAsync(MapExportDocument document, CancellationToken cancellationToken)
    {
        if (document.Geographies.Count == 0)
        {
            return [];
        }

        HashSet<CampaignMapGeographyType> existingGeographyIds = await context.CampaignGeographies
            .Select(geography => geography.CampaignMapGeographyTypeId)
            .ToHashSetAsync(cancellationToken);

        return [.. document.Geographies.Where(geography => existingGeographyIds.Contains(geography.GeographyTypeId) == false)];
    }

    /// <summary>
    /// Puts the biomes and geographies the archive would insert through the catalogue's own validators, and refuses the whole import if any row breaks a rule.
    /// </summary>
    /// <remarks>
    /// <para>
    /// These are global shared reference data rows, so a malformed archive would corrupt what every other campaign map reads. An import is a writer like any
    /// other, and cannot introduce a biome or geography the catalogue API would have refused — a colour that is not hex, a water biome carrying Stone, an
    /// elevated water geography.
    /// </para>
    /// <para>
    /// Only the rows that would be inserted are judged. An archive naming a biome this database already holds writes nothing, so what it claims about that one
    /// is not worth refusing a map over — the same reasoning that has <see cref="ValidateRiversAsync"/> read IsWater from this database rather than from the
    /// document.
    /// </para>
    /// <para>
    /// Run before either insert, because the import has no transaction spanning its steps: refusing here leaves nothing behind, while refusing between the two
    /// inserts would leave the new biomes committed.
    /// </para>
    /// </remarks>
    /// <exception cref="ProcessFailedException">A biome or geography the archive would insert breaks a catalogue rule.</exception>
    private static void RejectInvalidReferenceData(IReadOnlyCollection<MapExportBiome> biomes, IReadOnlyCollection<MapExportGeography> geographies)
    {
        ServiceResultBase biomeValidation = CampaignMapBiomeValidator.ValidateBiomes([.. biomes.Select(ToBiomeDto)]);
        ServiceResultBase geographyValidation = CampaignMapGeographyValidator.ValidateGeographies([.. geographies.Select(ToGeographyDto)]);

        string[] errors = [.. biomeValidation.Errors, .. geographyValidation.Errors];

        if (errors.Length == 0)
        {
            return;
        }

        throw new ProcessFailedException(
            $"The imported map's biomes and geographies are not valid, so nothing was imported. {string.Join(" ", errors)}");
    }

    /// <summary>
    /// The archive's biome as the catalogue's validator reads it.
    /// </summary>
    /// <remarks>
    /// Base values stay the whole numbers the archive carries, because that is the scale the rules are written against — the conversion to the scaled raw
    /// storage value happens on insert.
    /// </remarks>
    private static AddOrUpdateCampaignMapBiomeDto ToBiomeDto(MapExportBiome biome) => new()
    {
        BiomeType = biome.BiomeTypeId,
        Name = biome.Name,
        MovementCost = biome.MovementCost,
        DoesBlockSight = biome.DoesBlockSight,
        IsWater = biome.IsWater,
        IsTraversable = biome.IsTraversable,
        RegenerationPercent = biome.RegenerationPercent,
        IsPaintableOnCampaignMap = biome.IsPaintableOnCampaignMap,
        MapEditorHtmlColor = biome.MapEditorHtmlColor,
        CanBeElevated = biome.CanBeElevated,
        BaseForageValue = biome.BaseForageValue,
        BaseHuntValue = biome.BaseHuntValue,
        BaseFishValue = biome.BaseFishValue,
        BaseRiverFishValue = biome.BaseRiverFishValue,
        BaseFodderValue = biome.BaseFodderValue,
        BaseBoneValue = biome.BaseBoneValue,
        BaseWoodValue = biome.BaseWoodValue,
        BaseStoneValue = biome.BaseStoneValue
    };

    /// <summary>
    /// The archive's geography as the catalogue's validator reads it.
    /// </summary>
    private static AddOrUpdateCampaignMapGeographyDto ToGeographyDto(MapExportGeography geography) => new()
    {
        CampaignMapGeographyType = geography.GeographyTypeId,
        Name = geography.Name,
        RelativeElevation = geography.RelativeElevation,
        MovementCost = geography.MovementCost,
        IsWater = geography.IsWater,
        IsTraversable = geography.IsTraversable,
        MapEditorIcon = geography.MapEditorIcon,
        IsPaintableOnCampaignMap = geography.IsPaintableOnCampaignMap
    };

    /// <summary>
    /// Inserts the given biomes, which have already been judged and filtered down to the ones this database is missing.
    /// </summary>
    /// <remarks>Base asset values are exported as whole numbers and converted back to the scaled raw storage value here.</remarks>
    private async Task InsertBiomesAsync(IReadOnlyCollection<MapExportBiome> biomes, CancellationToken cancellationToken)
    {
        if (biomes.Count == 0)
        {
            return;
        }

        foreach (MapExportBiome exportBiome in biomes)
        {
            context.CampaignBiomes.Add(new CampaignBiome
            {
                BiomeTypeId = exportBiome.BiomeTypeId,
                Name = exportBiome.Name,
                MovementCost = exportBiome.MovementCost,
                DoesBlockSight = exportBiome.DoesBlockSight,
                IsWater = exportBiome.IsWater,
                IsTraversable = exportBiome.IsTraversable,
                RegenerationPercent = exportBiome.RegenerationPercent,
                IsPaintableOnCampaignMap = exportBiome.IsPaintableOnCampaignMap,
                MapEditorHtmlColor = exportBiome.MapEditorHtmlColor,
                CanBeElevated = exportBiome.CanBeElevated,
                // Base values are exported as whole numbers; convert back to the scaled raw storage value.
                BaseForageValue = ScaledResourceValue.ToRaw(exportBiome.BaseForageValue),
                BaseHuntValue = ScaledResourceValue.ToRaw(exportBiome.BaseHuntValue),
                BaseFishValue = ScaledResourceValue.ToRaw(exportBiome.BaseFishValue),
                BaseRiverFishValue = ScaledResourceValue.ToRaw(exportBiome.BaseRiverFishValue),
                BaseFodderValue = ScaledResourceValue.ToRaw(exportBiome.BaseFodderValue),
                BaseBoneValue = ScaledResourceValue.ToRaw(exportBiome.BaseBoneValue),
                BaseWoodValue = ScaledResourceValue.ToRaw(exportBiome.BaseWoodValue),
                BaseStoneValue = ScaledResourceValue.ToRaw(exportBiome.BaseStoneValue)
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Inserts the given geographies, which have already been judged and filtered down to the ones this database is missing.
    /// </summary>
    private async Task InsertGeographiesAsync(IReadOnlyCollection<MapExportGeography> geographies, CancellationToken cancellationToken)
    {
        if (geographies.Count == 0)
        {
            return;
        }

        foreach (MapExportGeography exportGeography in geographies)
        {
            context.CampaignGeographies.Add(new CampaignGeography
            {
                CampaignMapGeographyTypeId = exportGeography.GeographyTypeId,
                Name = exportGeography.Name,
                RelativeElevation = exportGeography.RelativeElevation,
                MovementCost = exportGeography.MovementCost,
                IsWater = exportGeography.IsWater,
                IsTraversable = exportGeography.IsTraversable,
                MapEditorIcon = exportGeography.MapEditorIcon,
                IsPaintableOnCampaignMap = exportGeography.IsPaintableOnCampaignMap
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Inserts a new <see cref="CampaignMapGalleryIndex"/> from the export, resolving a unique map name first.
    /// </summary>
    /// <remarks>The map already has its tiles, so it is recorded as <see cref="MapCreationStatus.Complete"/>.</remarks>
    private async Task<CampaignMapGalleryIndex> CreateIndexAsync(MapExportDocument document, CancellationToken cancellationToken)
    {
        MapExportIndex exportIndex = document.Map;

        // Import bypasses the create-map validator, so enforce name uniqueness here.
        List<string> existingNames = await context.CampaignMapGalleryIndex
            .Select(x => x.MapName)
            .ToListAsync(cancellationToken);

        string uniqueName = ResolveUniqueMapName(exportIndex.MapName, existingNames);

        var newIndex = new CampaignMapGalleryIndex
        {
            MapName = uniqueName,
            Description = exportIndex.Description,
            Width = exportIndex.Width,
            Height = exportIndex.Height,
            CreationEngine = exportIndex.CreationEngine,
            CreationStatus = MapCreationStatus.Complete,
            Status = "Creation complete",
            ErrorMessage = null,
            PropertiesJson = exportIndex.PropertiesJson,
            HorizontalWrap = exportIndex.HorizontalWrap,
            VerticalWrap = exportIndex.VerticalWrap,
            // CampaignMapOffsetId is the first tile's global id; set once the tiles are allocated below.
            CampaignMapOffsetId = -1
        };

        context.CampaignMapGalleryIndex.Add(newIndex);
        await context.SaveChangesAsync(cancellationToken);

        return newIndex;
    }

    /// <summary>
    /// Puts the document's rivers through the same authoring rules the map editor writes under, and refuses the import if any of
    /// them are broken.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An import is a writer like any other, so a hand-edited or foreign document cannot introduce a river the editor would not
    /// have let an author draw — one starting inland, or widening as it runs away from the coast.
    /// </para>
    /// <para>
    /// Whether a Biome is water is read from <b>this</b> database rather than from the document, because that is what will govern
    /// the map once it is imported: <see cref="ImportMissingBiomesAsync"/> leaves an existing Biome alone, so a document claiming
    /// something different about one does not change what it is here.
    /// </para>
    /// <para>
    /// Run before any tile is inserted. The import has no transaction spanning its steps, so refusing here rather than midway
    /// leaves the index behind but no tiles, which the failed Processing record already accounts for.
    /// </para>
    /// </remarks>
    /// <exception cref="ProcessFailedException">The document's rivers break an authoring rule.</exception>
    private async Task ValidateRiversAsync(MapExportDocument document, CampaignMapGalleryIndex newIndex, CancellationToken cancellationToken)
    {
        Dictionary<RiverEdgeKey, RiverWidth> riverEdges = [];

        foreach (MapExportRiverEdge edge in document.Rivers)
        {
            (int x, int y) = FromRelativeId(edge.RelativeId, newIndex.Width);

            if (edge.South != RiverWidth.None)
            {
                riverEdges[new RiverEdgeKey(x, y, RiverEdgeSide.South)] = edge.South;
            }

            if (edge.East != RiverWidth.None)
            {
                riverEdges[new RiverEdgeKey(x, y, RiverEdgeSide.East)] = edge.East;
            }
        }

        // A document with no Rivers section at all lands here too, and has nothing to check. That is every 1.0 export.
        if (riverEdges.Count == 0)
        {
            return;
        }

        HashSet<BiomeType> waterBiomes = [.. await context.CampaignBiomes
            .AsNoTracking()
            .Where(b => b.IsWater)
            .Select(b => b.BiomeTypeId)
            .ToListAsync(cancellationToken)];

        HashSet<Coord> waterTiles = [.. document.Tiles
            .Where(t => waterBiomes.Contains(t.BiomeTypeId))
            .Select(t => FromRelativeId(t.RelativeId, newIndex.Width))
            .Select(position => new Coord(position.X, position.Y))];

        var geometry = new CampaignMapGeometry(
            CampaignMapOffsetId: newIndex.CampaignMapOffsetId,
            Width: newIndex.Width,
            Height: newIndex.Height,
            WrapsHorizontally: newIndex.HorizontalWrap,
            WrapsVertically: newIndex.VerticalWrap);

        IReadOnlyCollection<RiverRuleViolation> violations = RiverNetworkRules.Validate(riverEdges, geometry, waterTiles);

        if (violations.Count > 0)
        {
            string detail = string.Join(" ", violations.Select(violation => $"{violation.Edge}: {violation.Reason}"));

            throw new ProcessFailedException($"The imported map's rivers are not valid. {detail}");
        }
    }

    /// <summary>The coordinate a row-major tile index refers to, which is how an export names a tile.</summary>
    private static (int X, int Y) FromRelativeId(int relativeId, int width) => (relativeId % width, relativeId / width);

    /// <summary>
    /// Inserts all tiles for the imported map, allocating globally-unique <c>CampaignMapGalleryId</c>s and
    /// reconstructing X/Y from each tile's row-major <c>RelativeId</c>.
    /// </summary>
    /// <remarks>
    /// <see cref="CampaignMapGallery.CampaignMapGalleryId"/> is not database-generated and is unique across
    /// every map, so ids are allocated as <c>MAX(CampaignMapGalleryId)+1</c>. The read and inserts run inside a
    /// transaction; background jobs are processed one at a time, but this keeps the allocation atomic.
    /// </remarks>
    private async Task ImportTilesAsync(MapExportDocument document, CampaignMapGalleryIndex newIndex, CancellationToken cancellationToken)
    {
        int width = newIndex.Width;

        // The river edges to put back on the tiles that own them, by the row-major index the export names them with. A tile with no
        // entry has no river, which is also what a document written before rivers existed says about every tile on the map.
        Dictionary<int, MapExportRiverEdge> riversByRelativeId = document.Rivers.ToDictionary(edge => edge.RelativeId);

        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        int maxExistingId = await context.CampaignMapGallery
            .Select(t => (int?)t.CampaignMapGalleryId)
            .MaxAsync(cancellationToken) ?? 0;

        int startId = maxExistingId + 1;
        int offset = 0;

        // Insert in RelativeId order so the allocated ids run in the same row-major order the generator uses.
        foreach (MapExportTile exportTile in document.Tiles.OrderBy(t => t.RelativeId))
        {
            riversByRelativeId.TryGetValue(exportTile.RelativeId, out MapExportRiverEdge? rivers);

            context.CampaignMapGallery.Add(new CampaignMapGallery
            {
                CampaignMapGalleryId = startId + offset,
                CampaignMapGalleryIndexId = newIndex.Id,
                XCoord = exportTile.RelativeId % width,
                YCoord = exportTile.RelativeId / width,
                BiomeTypeId = exportTile.BiomeTypeId,
                CampaignMapGeographyTypeId = exportTile.GeographyTypeId,
                SouthRiver = rivers?.South ?? RiverWidth.None,
                EastRiver = rivers?.East ?? RiverWidth.None,
                // FK scalars above drive the relationships; the required navigations are not needed for insert.
                Biome = null!,
                Geography = null!,
                Index = null!
            });

            offset++;
        }

        await context.SaveChangesAsync(cancellationToken);

        // The offset id mirrors what GenerateCampaignMapExecutor records: the first tile's global id.
        newIndex.CampaignMapOffsetId = startId;
        await context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Recreates the document's MapResource placements on the imported tiles, skipping any this database's catalogue cannot hold.
    /// </summary>
    /// <remarks>
    /// A placement is held to the rules the map editor places under, but one that breaks them is skipped rather than failing the import: the catalogue is this
    /// database's own, so a good export can name a type or scenario it lacks.
    /// </remarks>
    /// <returns>A warning for each type and reason that placements were skipped for.</returns>
    private async Task<List<string>> ImportMapResourcesAsync(MapExportDocument document, CampaignMapGalleryIndex newIndex, CancellationToken cancellationToken)
    {
        if (document.MapResources.Count == 0)
        {
            return [];
        }

        Dictionary<(int X, int Y), CampaignMapGallery> tilesByPosition = await context.CampaignMapGallery
            .AsNoTracking()
            .Where(tile => tile.CampaignMapGalleryIndexId == newIndex.Id)
            .ToDictionaryAsync(tile => (tile.XCoord, tile.YCoord), cancellationToken);

        List<MapResourceType> types = await context.MapResourceTypes
            .AsNoTracking()
            .AsSplitQuery()
            .Include(type => type.Habitats)
            .Include(type => type.DistributionScenarios)
            .ToListAsync(cancellationToken);

        // Case-insensitive to match the database's default collation.
        Dictionary<string, MapResourceType> typesByCode = types.ToDictionary(type => type.Code, StringComparer.OrdinalIgnoreCase);

        HashSet<(int TileId, byte Slot)> takenSlots = [];
        HashSet<(int TileId, int TypeId)> placedTypes = [];
        List<(string TypeName, string Reason, int X, int Y)> skipped = [];

        foreach (MapExportMapResource placement in document.MapResources)
        {
            (int x, int y) = FromRelativeId(placement.RelativeId, newIndex.Width);
            tilesByPosition.TryGetValue((x, y), out CampaignMapGallery? tile);
            typesByCode.TryGetValue(placement.MapResourceTypeCode, out MapResourceType? type);

            string? reason = FindPlacementProblem(placement, tile, type);

            if (reason == null && takenSlots.Contains((tile!.CampaignMapGalleryId, placement.Slot)))
            {
                reason = "the slot is already taken";
            }

            if (reason == null && placedTypes.Contains((tile!.CampaignMapGalleryId, type!.Id)))
            {
                reason = "the tile already has it";
            }

            if (reason != null)
            {
                skipped.Add((type?.DisplayName ?? placement.MapResourceTypeCode, reason, x, y));
                continue;
            }

            takenSlots.Add((tile!.CampaignMapGalleryId, placement.Slot));
            placedTypes.Add((tile.CampaignMapGalleryId, type!.Id));

            context.CampaignMapGalleryResources.Add(new CampaignMapGalleryResource
            {
                CampaignMapGalleryId = tile.CampaignMapGalleryId,
                MapResourceTypeId = type.Id,
                Slot = placement.Slot,
                InitialQuantity = ScaledResourceValue.ToRaw(placement.InitialQuantity),
                MapResourceDistributionScenarioId = type.DistributionScenarios
                    .SingleOrDefault(scenario => scenario.ScenarioNumber == placement.DistributionScenarioNumber)?.Id
            });
        }

        await context.SaveChangesAsync(cancellationToken);

        return [.. skipped
            .GroupBy(skip => (skip.TypeName, skip.Reason))
            .Select(group => DescribeSkipped(group.Key.TypeName, group.Key.Reason, [.. group.Select(skip => (skip.X, skip.Y))]))];
    }

    /// <summary>
    /// Why the placement cannot exist on the tile in this database, or <see langword="null"/> when it can.
    /// </summary>
    private static string? FindPlacementProblem(MapExportMapResource placement, CampaignMapGallery? tile, MapResourceType? type)
    {
        if (type == null)
        {
            return "this database has no such MapResourceType";
        }

        if (tile == null)
        {
            return "the map has no such tile";
        }

        if (placement.Slot is < CampaignMapGalleryResource.MIN_SLOT or > CampaignMapGalleryResource.MAX_SLOT)
        {
            return $"slot {placement.Slot} does not exist";
        }

        bool hasHabitat = type.Habitats.Any(habitat =>
            habitat.BiomeTypeId == tile.BiomeTypeId
            && (habitat.CampaignMapGeographyTypeId == null || habitat.CampaignMapGeographyTypeId == tile.CampaignMapGeographyTypeId));

        if (hasHabitat == false)
        {
            return "it has no habitat for the tile's Biome and Geography";
        }

        if (placement.DistributionScenarioNumber != null
            && (type.IsDistribution == false || type.DistributionScenarios.Any(scenario => scenario.ScenarioNumber == placement.DistributionScenarioNumber) == false))
        {
            return $"it has no scenario {placement.DistributionScenarioNumber} in this database";
        }

        if (placement.InitialQuantity != null && (type.IsDistribution || type.IsStratified))
        {
            return "it does not start from a single quantity in this database";
        }

        if (placement.InitialQuantity < 0)
        {
            return "its starting quantity is negative";
        }

        return null;
    }

    /// <summary>
    /// One warning for every tile a type was skipped on for the same reason, since a missing type can be on hundreds of them.
    /// </summary>
    private static string DescribeSkipped(string typeName, string reason, IReadOnlyList<(int X, int Y)> positions)
    {
        const int maxListedTiles = 5;

        string listed = string.Join(", ", positions.Take(maxListedTiles).Select(position => $"({position.X},{position.Y})"));
        string more = positions.Count > maxListedTiles ? $" and {positions.Count - maxListedTiles} more" : string.Empty;

        return $"{typeName} was skipped at {listed}{more}: {reason}.";
    }

    /// <summary>
    /// Inserts the authored start positions for the imported map, tied to the new index.
    /// </summary>
    private async Task ImportStartPositionsAsync(MapExportDocument document, int newIndexId, CancellationToken cancellationToken)
    {
        if (document.StartPositions.Count == 0)
        {
            return;
        }

        foreach (MapExportStartPosition exportPosition in document.StartPositions)
        {
            context.CampaignMapStartPositions.Add(new CampaignMapStartPosition
            {
                CampaignMapGalleryIndexId = newIndexId,
                XCoord = exportPosition.XCoord,
                YCoord = exportPosition.YCoord,
                DisplayName = exportPosition.DisplayName,
                LocationScore = exportPosition.LocationScore
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Enqueues a preview-render job for the newly imported map so the preview PNGs are regenerated locally.
    /// </summary>
    private async Task EnqueuePreviewRenderAsync(int newIndexId, CancellationToken cancellationToken)
    {
        // Metadata key matches the convention read by RenderCampaignMapPreviewExecutor.
        string metadataJson = JsonSerializer.Serialize(new { campaignMapGalleryIndexId = newIndexId });

        var renderProcessing = new Processing
        {
            ProcessType = ProcessType.RenderCampaignMapPreview,
            Status = ProcessingStatus.Pending,
            StartedAt = DateTime.UtcNow,
            MetadataJson = metadataJson
        };

        context.Processing.Add(renderProcessing);
        await context.SaveChangesAsync(cancellationToken);

        await processingChannel.Writer.WriteAsync(renderProcessing.ProcessingId, cancellationToken);

        logger.LogInformation(
            "Preview render job enqueued after import. ProcessingId: {ProcessingId}, CampaignMapGalleryIndexId: {IndexId}",
            renderProcessing.ProcessingId, newIndexId);
    }

    /// <summary>
    /// Resolves a map name that is unique among <paramref name="existingNames"/>, appending <c>" (N)"</c>
    /// (N from 2) on collision and keeping the result within the column length limit.
    /// </summary>
    private static string ResolveUniqueMapName(string desiredName, IEnumerable<string> existingNames)
    {
        const int maxLength = CampaignMapGalleryIndex.MAX_MAP_NAME_LENGTH;

        // Map-name comparison is case-insensitive to match the database's default collation.
        var taken = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);

        string baseName = desiredName.Length > maxLength ? desiredName[..maxLength] : desiredName;
        if (!taken.Contains(baseName))
        {
            return baseName;
        }

        for (int n = 2; ; n++)
        {
            string suffix = $" ({n})";

            // Truncate the base name so the candidate (base + suffix) still fits within the column limit.
            string trimmedBase = desiredName.Length + suffix.Length > maxLength
                ? desiredName[..(maxLength - suffix.Length)]
                : desiredName;

            string candidate = trimmedBase + suffix;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    /// <summary>
    /// Deletes the staged upload, swallowing and logging any failure (cleanup must never fail the job).
    /// </summary>
    private void TryDeleteStagedZip(string zipPath)
    {
        if (string.IsNullOrWhiteSpace(zipPath))
        {
            return;
        }

        try
        {
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to delete staged import zip {ZipPath}.", zipPath);
        }
    }

    /// <summary>
    /// Persists a progress percentage update to the Processing record.
    /// </summary>
    private async Task UpdateProgressAsync(Processing processing, byte percent, CancellationToken cancellationToken)
    {
        processing.ProgressPercent = percent;
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Reads the <c>importZipPath</c> value from the Processing record's MetadataJson.
    /// </summary>
    private static string ExtractImportZipPath(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            throw new InvalidOperationException("Processing record is missing MetadataJson.");
        }

        using JsonDocument doc = JsonDocument.Parse(metadataJson);
        if (!doc.RootElement.TryGetProperty("importZipPath", out JsonElement prop) ||
            prop.GetString() is not { Length: > 0 } path)
        {
            throw new InvalidOperationException("MetadataJson does not contain a valid 'importZipPath' property.");
        }

        return path;
    }
}
