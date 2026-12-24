using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapGallery.Classes;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Enums.System;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.MapGallery.Handlers;

/// <summary>
/// Creates a <see cref="Processing"/> record for a gallery map deletion and enqueues it for background processing.
/// </summary>
/// <remarks>
/// <para>
/// Returns the new <c>ProcessingId</c> so the caller can poll <c>GET /system/status</c> while the purge runs. The work itself is done by
/// <c>GalleryMapDeleteExecutor</c>; this handler only decides whether the job should be created at all.
/// </para>
/// <para>
/// Games made from the map do not block it: setup copies everything a game needs, the campaign map seed included, onto the game. A job still generating,
/// rendering, exporting or deleting the same map does, since deleting the rows out from under it would fail it part way.
/// </para>
/// </remarks>
public record InitiateGalleryMapDeleteRequest(int CampaignMapGalleryIndexId) : IRequest<ServiceResult<int>>;

internal class InitiateGalleryMapDeleteRequestValidator : Validator<InitiateGalleryMapDeleteRequest>
{
    public InitiateGalleryMapDeleteRequestValidator()
    {
        RuleFor(x => x.CampaignMapGalleryIndexId)
            .GreaterThan(0).WithMessage("Campaign Map Gallery Index Id is required.");
    }
}

internal class InitiateGalleryMapDeleteHandler(
    ILogger<InitiateGalleryMapDeleteHandler> logger,
    AscendantEmpireContext context,
    IBackgroundProcessingChannel processingChannel
) : IRequestHandler<InitiateGalleryMapDeleteRequest, ServiceResult<int>>
{
    public async Task<ServiceResult<int>> Handle(InitiateGalleryMapDeleteRequest request, CancellationToken cancellationToken)
    {
        int mapId = request.CampaignMapGalleryIndexId;

        bool mapExists = await context.CampaignMapGalleryIndex.AnyAsync(m => m.Id == mapId, cancellationToken);

        if (mapExists == false)
        {
            return ServiceResult<int>.NotFound($"Gallery map {mapId} was not found.");
        }

        IReadOnlyList<ProcessType> unfinishedJobs = await GalleryMapJobQueue.GetUnfinishedJobsOnMapAsync(context, mapId, cancellationToken);

        if (unfinishedJobs.Contains(ProcessType.DeleteGalleryMap))
        {
            return ServiceResult<int>.Conflict($"Gallery map {mapId} is already being deleted.");
        }

        if (unfinishedJobs.Count > 0)
        {
            return ServiceResult<int>.Conflict($"Gallery map {mapId} has a {unfinishedJobs[0]} job still running. Try again once it has finished.");
        }

        int processingId = await GalleryMapJobQueue.EnqueueDeleteAsync(context, processingChannel, mapId, cancellationToken);

        logger.LogInformation("Gallery map delete job enqueued. ProcessingId: {ProcessingId}, CampaignMapGalleryIndexId: {CampaignMapGalleryIndexId}", processingId, mapId);

        return ServiceResult<int>.Created(processingId);
    }
}
