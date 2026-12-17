using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Classes;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Game.Handlers;

/// <summary>
/// Queues one background job that deletes every Game in the database.
/// </summary>
/// <remarks>
/// <para>
/// The Games are fixed when the job is queued: one created after this call is not touched by it. Any Game already named by an unfinished delete job is left
/// to that job rather than being purged twice at once.
/// </para>
/// <para>
/// One job rather than one per Game, so the caller has a single processId to poll and a single progress bar to show.
/// </para>
/// </remarks>
public record InitiateAllGamesDeleteRequest() : IRequest<ServiceResult<int>>;

internal class InitiateAllGamesDeleteHandler(
    ILogger<InitiateAllGamesDeleteHandler> logger,
    AscendantEmpireContext context,
    IBackgroundProcessingChannel processingChannel
) : IRequestHandler<InitiateAllGamesDeleteRequest, ServiceResult<int>>
{
    public async Task<ServiceResult<int>> Handle(InitiateAllGamesDeleteRequest request, CancellationToken cancellationToken)
    {
        List<int> allGameIds = await context.GameIndex
            .AsNoTracking()
            .OrderBy(g => g.Id)
            .Select(g => g.Id)
            .ToListAsync(cancellationToken);

        if (allGameIds.Count == 0)
        {
            return ServiceResult<int>.NotFound("There are no games to delete.");
        }

        HashSet<int> gameIdsBeingDeleted = await GameDeleteQueue.GetGameIdsBeingDeletedAsync(context, cancellationToken);

        List<int> gameIdsToDelete = allGameIds
            .Where(id => gameIdsBeingDeleted.Contains(id) == false)
            .ToList();

        if (gameIdsToDelete.Count == 0)
        {
            return ServiceResult<int>.Conflict("Every game is already being deleted.");
        }

        int processingId = await GameDeleteQueue.EnqueueAsync(context, processingChannel, gameIdsToDelete, cancellationToken);

        logger.LogInformation(
            "Delete-all games job enqueued. ProcessingId: {ProcessingId}, GameCount: {GameCount}",
            processingId, gameIdsToDelete.Count);

        return ServiceResult<int>.Created(processingId);
    }
}
