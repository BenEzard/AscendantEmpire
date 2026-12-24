using System.Text.Json;

using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapGallery.Classes;
using AscendantEmpire.Application.Features.Maps.MapGallery.Handlers;
using AscendantEmpire.Application.Options;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.MapGallery;

/// <summary>
/// Cover for the endpoint side of deleting a gallery map: whether the job should be created at all, and what it carries when it is.
/// </summary>
/// <remarks>
/// In-memory: the handler only reads, inserts one row and writes to a channel. The purge itself is covered by <see cref="GalleryMapDeleteExecutorTests"/>.
/// </remarks>
[TestFixture]
internal class InitiateGalleryMapDeleteHandlerTests : InMemoryTestBase
{
    private BackgroundProcessingChannel _channel = null!;

    [SetUp]
    public void SetUp()
    {
        _channel = new BackgroundProcessingChannel(Options.Create(new BackgroundProcessingSettings { ChannelCapacity = 10 }));
    }

    [Test, Description("A map that exists is queued for deletion, its id travels on the job, and the processId reaches the channel so the job does not sit Pending for ever.")]
    public async Task ShouldQueueTheJobCarryingTheMapIdAsync()
    {
        int mapId = await SeedMapAsync("Doomed");

        ServiceResult<int> result = await HandleAsync(mapId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        Processing job = await context.Processing.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Created));
            Assert.That(result.SuccessValue, Is.EqualTo(job.ProcessingId));
            Assert.That(job.ProcessType, Is.EqualTo(ProcessType.DeleteGalleryMap));
            Assert.That(job.Status, Is.EqualTo(ProcessingStatus.Pending));
            Assert.That(GalleryMapJobQueue.TryReadMapId(job.MetadataJson), Is.EqualTo(mapId));
            Assert.That(_channel.Reader.TryRead(out int queuedProcessId), Is.True);
            Assert.That(queuedProcessId, Is.EqualTo(job.ProcessingId));
        }
    }

    [Test, Description("Deleting a map that isn't there answers 404 rather than queuing a job that could only fail.")]
    public async Task ShouldReturnNotFoundWhenTheMapDoesNotExistAsync()
    {
        ServiceResult<int> result = await HandleAsync(999);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
            Assert.That(context.Processing, Is.Empty);
        }
    }

    [TestCase(ProcessType.DeleteGalleryMap, "campaignMapGalleryIndexId", Description = "A delete of the same map already underway blocks a second, since two purges would race over its rows.")]
    [TestCase(ProcessType.GenerateCampaignMap, "campaignMapGalleryIndexId", Description = "A map still being generated cannot be deleted out from under the generator.")]
    [TestCase(ProcessType.RenderCampaignMapPreview, "campaignMapGalleryIndexId", Description = "A map whose previews are still rendering cannot be deleted out from under the renderer.")]
    [TestCase(ProcessType.ExportGalleryMap, "mapGalleryIndexId", Description = "A map still exporting cannot be deleted; the export job names the map under its own older key.")]
    public async Task ShouldReturnConflictWhileAnotherJobIsWorkingOnTheMapAsync(ProcessType processType, string metadataKey)
    {
        int mapId = await SeedMapAsync("Busy");
        await SeedJobAsync(processType, ProcessingStatus.InProgress, metadataKey, mapId);

        ServiceResult<int> result = await HandleAsync(mapId);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Conflict));
    }

    [TestCase(ProcessingStatus.Complete, Description = "A finished job on the map does not block its delete.")]
    [TestCase(ProcessingStatus.Failed, Description = "A failed delete must be retryable, or a purge that broke half way could never be finished off.")]
    public async Task ShouldQueueTheJobWhenTheOnlyOtherJobOnTheMapHasFinishedAsync(ProcessingStatus status)
    {
        int mapId = await SeedMapAsync("Doomed");
        await SeedJobAsync(ProcessType.DeleteGalleryMap, status, "campaignMapGalleryIndexId", mapId);

        ServiceResult<int> result = await HandleAsync(mapId);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Created));
    }

    [Test, Description("A job running on a different map does not block this one, since they touch no rows in common.")]
    public async Task ShouldQueueTheJobWhenAnotherMapIsBusyAsync()
    {
        int mapId = await SeedMapAsync("Doomed");
        int otherMapId = await SeedMapAsync("Busy");
        await SeedJobAsync(ProcessType.GenerateCampaignMap, ProcessingStatus.InProgress, "campaignMapGalleryIndexId", otherMapId);

        ServiceResult<int> result = await HandleAsync(mapId);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Created));
    }

    [Test, Description("A map id of zero or less is rejected by the validator, so a malformed route never reaches the database.")]
    public void ShouldFailValidationWhenTheMapIdIsNotPositive()
    {
        var validator = new InitiateGalleryMapDeleteRequestValidator();

        Assert.That(validator.Validate(new InitiateGalleryMapDeleteRequest(0)).IsValid, Is.False);
    }

    private async Task<ServiceResult<int>> HandleAsync(int mapId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var handler = new InitiateGalleryMapDeleteHandler(new NullLogger<InitiateGalleryMapDeleteHandler>(), context, _channel);

        return await handler.Handle(new InitiateGalleryMapDeleteRequest(mapId), CancellationToken.None);
    }

    private async Task<int> SeedMapAsync(string name)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var index = new CampaignMapGalleryIndex { MapName = name, Width = 1, Height = 1, Status = "Ready", PropertiesJson = "{}" };
        context.CampaignMapGalleryIndex.Add(index);
        await context.SaveChangesAsync();

        return index.Id;
    }

    private async Task SeedJobAsync(ProcessType processType, ProcessingStatus status, string metadataKey, int mapId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Processing.Add(new Processing
        {
            ProcessType = processType,
            Status = status,
            StartedAt = DateTime.UtcNow,
            MetadataJson = JsonSerializer.Serialize(new Dictionary<string, int> { [metadataKey] = mapId })
        });

        await context.SaveChangesAsync();
    }
}
