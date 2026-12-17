using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Game.Classes;

/// <summary>
/// The pieces of queuing a <see cref="ProcessType.DeleteGame"/> job that the single-game and delete-all handlers share.
/// </summary>
internal static class GameDeleteQueue
{
    /// <summary>
    /// The ids of every Game named by a delete job that is still queued or running.
    /// </summary>
    /// <remarks>
    /// Two purges of the same Game racing each other would have the second one deleting rows out from under the first, so callers use this to refuse or
    /// skip those Games. The targets live inside <c>MetadataJson</c>, which is opaque to the database, so the small set of unfinished delete jobs is read
    /// into memory and filtered there — there are never more than a handful, and it keeps the query provider-agnostic.
    /// </remarks>
    public static async Task<HashSet<int>> GetGameIdsBeingDeletedAsync(AscendantEmpireContext context, CancellationToken cancellationToken)
    {
        List<string?> unfinishedDeleteJobs = await context.Processing
            .AsNoTracking()
            .Where(p => p.ProcessType == ProcessType.DeleteGame)
            .Where(p => p.Status == ProcessingStatus.Pending || p.Status == ProcessingStatus.InProgress)
            .Select(p => p.MetadataJson)
            .ToListAsync(cancellationToken);

        return unfinishedDeleteJobs
            .SelectMany(metadata => GameDeleteMetadata.TryRead(metadata) ?? [])
            .ToHashSet();
    }

    /// <summary>
    /// Persists a Pending delete job for <paramref name="gameIds"/> and hands it to the background channel.
    /// </summary>
    /// <returns>The new job's <c>ProcessingId</c>, for the caller to poll.</returns>
    public static async Task<int> EnqueueAsync(
        AscendantEmpireContext context,
        IBackgroundProcessingChannel processingChannel,
        IReadOnlyCollection<int> gameIds,
        CancellationToken cancellationToken)
    {
        var processing = new Processing
        {
            ProcessType = ProcessType.DeleteGame,
            Status = ProcessingStatus.Pending,
            // StartedAt is overwritten when processing begins; set now so the column satisfies its non-null constraint.
            StartedAt = DateTime.UtcNow,
            MetadataJson = GameDeleteMetadata.Write(gameIds)
        };

        context.Processing.Add(processing);
        await context.SaveChangesAsync(cancellationToken);

        await processingChannel.Writer.WriteAsync(processing.ProcessingId, cancellationToken);

        return processing.ProcessingId;
    }
}
