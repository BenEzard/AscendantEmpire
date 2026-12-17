using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Classes;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Game.Handlers;

/// <summary>
/// Creates a <see cref="Processing"/> record for a Game deletion and enqueues it for background processing.
/// </summary>
/// <remarks>
/// <para>
/// Returns the new <c>ProcessingId</c> so the caller can poll <c>GET /system/status</c> while the purge runs. The work itself is done by
/// <c>GameDeleteExecutor</c>; this handler only decides whether the job should be created at all.
/// </para>
/// <para>
/// The deletion is not restricted by the Game's status. A game that is part-built, mid-play or abandoned is exactly the kind an administrator needs to be
/// able to remove, and refusing any of those would leave the wreckage no way out.
/// </para>
/// </remarks>
public record InitiateGameDeleteRequest(int GameId) : IRequest<ServiceResult<int>>;

internal class InitiateGameDeleteRequestValidator : Validator<InitiateGameDeleteRequest>
{
    public InitiateGameDeleteRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");
    }
}

internal class InitiateGameDeleteHandler(
    ILogger<InitiateGameDeleteHandler> logger,
    AscendantEmpireContext context,
    IBackgroundProcessingChannel processingChannel
) : IRequestHandler<InitiateGameDeleteRequest, ServiceResult<int>>
{
    public async Task<ServiceResult<int>> Handle(InitiateGameDeleteRequest request, CancellationToken cancellationToken)
    {
        bool gameExists = await context.GameIndex.AnyAsync(g => g.Id == request.GameId, cancellationToken);

        if (gameExists == false)
        {
            return ServiceResult<int>.NotFound($"Game {request.GameId} was not found.");
        }

        HashSet<int> gameIdsBeingDeleted = await GameDeleteQueue.GetGameIdsBeingDeletedAsync(context, cancellationToken);

        if (gameIdsBeingDeleted.Contains(request.GameId))
        {
            return ServiceResult<int>.Conflict($"Game {request.GameId} is already being deleted.");
        }

        int processingId = await GameDeleteQueue.EnqueueAsync(context, processingChannel, [request.GameId], cancellationToken);

        logger.LogInformation("Game delete job enqueued. ProcessingId: {ProcessingId}, GameId: {GameId}", processingId, request.GameId);

        return ServiceResult<int>.Created(processingId);
    }
}
