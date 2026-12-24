using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapGallery.Classes;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Maps.MapGallery.Executors;

/// <summary>
/// Executes <see cref="ProcessType.DeleteGalleryMap"/> jobs: permanently removes a gallery map, every row hanging off it, and its preview images.
/// </summary>
/// <remarks>
/// <para>
/// Nothing cascades: every <c>mapgallery</c> foreign key is <c>NoAction</c>, so the purge is a hand-ordered sequence of bulk deletes, children before parents,
/// in one transaction, so a failure part way leaves the map whole.
/// </para>
/// <para>
/// The preview PNGs are deleted only after the transaction commits, so a rolled-back purge never leaves a map without its previews. A file that will not
/// delete does not fail the job, since the rows are already gone; it is reported as a warning instead.
/// </para>
/// <para>
/// <b>What survives.</b> Games made from the map, which carry their own copy of everything they need, and the Biome, Geography and MapResource catalogues the
/// tiles and placements name.
/// </para>
/// </remarks>
internal sealed class GalleryMapDeleteExecutor(
    AscendantEmpireContext context,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ILogger<GalleryMapDeleteExecutor> logger
) : IProcessExecutor
{
    /// <summary>
    /// Progress is reserved either side of the delete steps: this much before the first one, and the rest of the way to 100 after the last.
    /// </summary>
    private const int _PROGRESS_BEFORE_DELETES = 5;
    private const int _PROGRESS_AFTER_DELETES = 95;

    public ProcessType ProcessType => ProcessType.DeleteGalleryMap;

    public async Task ExecuteAsync(Processing processing, CancellationToken cancellationToken)
    {
        int processingId = processing.ProcessingId;

        processing.Status = ProcessingStatus.InProgress;
        processing.StartedAt = DateTime.UtcNow;
        processing.ProgressPercent = _PROGRESS_BEFORE_DELETES;
        await context.SaveChangesAsync(cancellationToken);

        try
        {
            int mapId = GalleryMapJobQueue.TryReadMapId(processing.MetadataJson)
                ?? throw new InvalidOperationException("Processing record does not carry the id of the gallery map to delete.");

            logger.LogInformation("Starting delete of gallery map {CampaignMapGalleryIndexId} for ProcessingId {ProcessingId}.", mapId, processingId);

            (int rowsDeleted, string?[] previewPaths) = await PurgeMapAsync(mapId, processing, cancellationToken);

            List<string> warnings = DeletePreviewFiles(mapId, previewPaths);

            processing.Status = ProcessingStatus.Complete;
            processing.ProgressPercent = 100;
            processing.CompletedAt = DateTime.UtcNow;
            processing.ResultReference = $"Deleted gallery map {mapId} and {rowsDeleted} row(s).";
            processing.Warnings = warnings.Count > 0 ? warnings : null;
            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Gallery map delete job {ProcessingId} complete. {Summary}", processingId, processing.ResultReference);
        }
        catch (Exception ex)
        {
            string correlationId = UnexpectedError.CreateCorrelationId();
            logger.LogError(ex, "Gallery map delete failed for ProcessingId {ProcessingId}. Correlation id {CorrelationId}.", processingId, correlationId);

            processing.Status = ProcessingStatus.Failed;
            processing.CompletedAt = DateTime.UtcNow;
            processing.ErrorMessage = ProcessFailedException.GetRecordedError(ex, correlationId);

            // Use a non-cancellable token so the failure is persisted even during shutdown.
            await context.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Deletes the map and everything hanging off it, in one transaction.
    /// </summary>
    /// <returns>How many rows the purge removed, and the preview image paths the index row held.</returns>
    /// <remarks>
    /// Runs on its own context, separate from the one tracking the <see cref="Processing"/> record, so progress updates are committed as they happen rather
    /// than being trapped inside this transaction.
    /// </remarks>
    private async Task<(int RowsDeleted, string?[] PreviewPaths)> PurgeMapAsync(int mapId, Processing processing, CancellationToken cancellationToken)
    {
        await using AscendantEmpireContext purge = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await purge.Database.BeginTransactionAsync(cancellationToken);

        string?[] previewPaths = await purge.CampaignMapGalleryIndex
            .Where(m => m.Id == mapId)
            .Select(m => new[] { m.GeographyMapPath, m.BiomeMapPath })
            .SingleOrDefaultAsync(cancellationToken) ?? [];

        List<(string Label, Func<Task<int>> Delete)> steps =
        [
            // Placements name the tiles, so they go first. They carry no index id, so they are scoped through their tile.
            ("map resource placements", () => purge.CampaignMapGalleryResources
                .Where(r => purge.CampaignMapGallery.Any(t => t.CampaignMapGalleryIndexId == mapId && t.CampaignMapGalleryId == r.CampaignMapGalleryId))
                .ExecuteDeleteAsync(cancellationToken)),

            ("start positions", () => purge.CampaignMapStartPositions
                .Where(p => p.CampaignMapGalleryIndexId == mapId)
                .ExecuteDeleteAsync(cancellationToken)),

            ("tiles", () => purge.CampaignMapGallery
                .Where(t => t.CampaignMapGalleryIndexId == mapId)
                .ExecuteDeleteAsync(cancellationToken)),

            ("map", () => purge.CampaignMapGalleryIndex
                .Where(m => m.Id == mapId)
                .ExecuteDeleteAsync(cancellationToken)),
        ];

        int rowsDeleted = 0;

        for (int stepIndex = 0; stepIndex < steps.Count; stepIndex++)
        {
            (string label, Func<Task<int>> delete) = steps[stepIndex];

            int rows = await delete();
            rowsDeleted += rows;

            logger.LogDebug("Gallery map {CampaignMapGalleryIndexId}: deleted {RowCount} {Label}.", mapId, rows, label);

            await ReportProgressAsync(processing, stepIndex + 1, steps.Count, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return (rowsDeleted, previewPaths);
    }

    /// <summary>
    /// Deletes the map's preview images, returning a warning for each one that would not go.
    /// </summary>
    private List<string> DeletePreviewFiles(int mapId, string?[] previewPaths)
    {
        List<string> warnings = [];

        foreach (string path in previewPaths.OfType<string>().Where(path => string.IsNullOrWhiteSpace(path) == false))
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Preview image {PreviewPath} of deleted gallery map {CampaignMapGalleryIndexId} could not be deleted.", path, mapId);
                warnings.Add($"The preview image {Path.GetFileName(path)} could not be deleted.");
            }
        }

        return warnings;
    }

    /// <summary>
    /// Persists how far through the delete steps the purge has got, scaled into the band reserved for them.
    /// </summary>
    private async Task ReportProgressAsync(Processing processing, int stepsDone, int stepCount, CancellationToken cancellationToken)
    {
        int span = _PROGRESS_AFTER_DELETES - _PROGRESS_BEFORE_DELETES;

        processing.ProgressPercent = (byte)(_PROGRESS_BEFORE_DELETES + (span * stepsDone / stepCount));

        await context.SaveChangesAsync(cancellationToken);
    }
}
