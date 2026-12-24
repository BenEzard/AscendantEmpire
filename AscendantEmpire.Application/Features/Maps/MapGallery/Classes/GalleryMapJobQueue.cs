using System.Text.Json;

using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.MapGallery.Classes;

/// <summary>
/// Queues <see cref="ProcessType.DeleteGalleryMap"/> jobs, and tells whether a gallery map has a background job still working on it.
/// </summary>
/// <remarks>
/// <para>
/// A <c>Processing</c> row has no foreign key, so the map a job works on travels in <c>MetadataJson</c>. The generate, render and delete jobs carry it as
/// <c>campaignMapGalleryIndexId</c>; the export job, written earlier, as <c>mapGalleryIndexId</c>. Both are read here so the check covers every job that touches a map.
/// </para>
/// <para>
/// The unfinished jobs are few, so they are read into memory and their JSON parsed there.
/// </para>
/// </remarks>
internal static class GalleryMapJobQueue
{
    private const string _MAP_ID_PROPERTY = "campaignMapGalleryIndexId";
    private const string _EXPORT_MAP_ID_PROPERTY = "mapGalleryIndexId";

    private static readonly ProcessType[] _JOBS_ON_A_MAP = [ProcessType.GenerateCampaignMap, ProcessType.RenderCampaignMapPreview, ProcessType.ExportGalleryMap, ProcessType.DeleteGalleryMap];

    /// <summary>
    /// The unfinished jobs that work on <paramref name="campaignMapGalleryIndexId"/>, by type.
    /// </summary>
    public static async Task<IReadOnlyList<ProcessType>> GetUnfinishedJobsOnMapAsync(AscendantEmpireContext context, int campaignMapGalleryIndexId, CancellationToken cancellationToken)
    {
        var unfinishedJobs = await context.Processing
            .AsNoTracking()
            .Where(p => _JOBS_ON_A_MAP.Contains(p.ProcessType))
            .Where(p => p.Status == ProcessingStatus.Pending || p.Status == ProcessingStatus.InProgress)
            .Select(p => new { p.ProcessType, p.MetadataJson })
            .ToListAsync(cancellationToken);

        return [.. unfinishedJobs.Where(job => TryReadMapId(job.MetadataJson) == campaignMapGalleryIndexId).Select(job => job.ProcessType)];
    }

    /// <summary>
    /// Persists a Pending delete job for the map and hands it to the background channel.
    /// </summary>
    /// <returns>The new job's <c>ProcessingId</c>, for the caller to poll.</returns>
    public static async Task<int> EnqueueDeleteAsync(
        AscendantEmpireContext context,
        IBackgroundProcessingChannel processingChannel,
        int campaignMapGalleryIndexId,
        CancellationToken cancellationToken)
    {
        var processing = new Processing
        {
            ProcessType = ProcessType.DeleteGalleryMap,
            Status = ProcessingStatus.Pending,
            // StartedAt is overwritten when processing begins; set now so the column satisfies its non-null constraint.
            StartedAt = DateTime.UtcNow,
            MetadataJson = WriteMapId(campaignMapGalleryIndexId)
        };

        context.Processing.Add(processing);
        await context.SaveChangesAsync(cancellationToken);

        await processingChannel.Writer.WriteAsync(processing.ProcessingId, cancellationToken);

        return processing.ProcessingId;
    }

    /// <summary>
    /// Builds the <c>MetadataJson</c> value for a job on <paramref name="campaignMapGalleryIndexId"/>.
    /// </summary>
    public static string WriteMapId(int campaignMapGalleryIndexId)
    {
        return JsonSerializer.Serialize(new Dictionary<string, int> { [_MAP_ID_PROPERTY] = campaignMapGalleryIndexId });
    }

    /// <summary>
    /// Reads the gallery map id back out of a job's <c>MetadataJson</c>.
    /// </summary>
    /// <returns>The map id, or null when the metadata is missing, unparseable, or names no map.</returns>
    public static int? TryReadMapId(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(metadataJson);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (string property in new[] { _MAP_ID_PROPERTY, _EXPORT_MAP_ID_PROPERTY })
            {
                if (document.RootElement.TryGetProperty(property, out JsonElement element) && element.TryGetInt32(out int mapId))
                {
                    return mapId;
                }
            }

            return null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
