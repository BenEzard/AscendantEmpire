using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapGallery.Classes;
using AscendantEmpire.Application.Features.Maps.MapGallery.Executors;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;
using AscendantEmpire.Tests.Features.Maps.MapResources;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.MapGallery;

/// <summary>
/// Cover for the gallery map purge: that deleting a map removes its tiles, placements, start positions, index row and preview images, and nothing of any other map.
/// </summary>
/// <remarks>
/// Containerised, because the order the purge depends on is only real while the database enforces the foreign keys, and every step is an <c>ExecuteDeleteAsync</c>
/// inside an explicit transaction.
/// </remarks>
[TestFixture]
internal class GalleryMapDeleteExecutorTests : SqlServerTestBase
{
    private string _previewDirectory = null!;
    private int _mapId;
    private int _otherMapId;

    [SetUp]
    public async Task SeedMapsAsync()
    {
        _previewDirectory = Path.Combine(Path.GetTempPath(), "AscendantEmpireTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_previewDirectory);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        MapResourceTestCatalogue catalogue = await MapResourceTestSeed.SeedCatalogueAsync(context);
        await MapResourceTestSeed.EnsureGeographyAsync(context, CampaignMapGeographyType.Flat);

        _mapId = await SeedMapAsync(context, "Doomed", startTileId: 1, catalogue.BerryTypeId);
        _otherMapId = await SeedMapAsync(context, "Bystander", startTileId: 100, catalogue.BerryTypeId);
    }

    [TearDown]
    public void DeletePreviewDirectory()
    {
        if (Directory.Exists(_previewDirectory))
        {
            Directory.Delete(_previewDirectory, recursive: true);
        }
    }

    [Test, Description("Every row of the map goes - placements, start positions, tiles and the index - in the order the NoAction foreign keys demand.")]
    public async Task ShouldRemoveEveryRowOfTheMapAsync()
    {
        Processing job = await ExecuteDeleteAsync(GalleryMapJobQueue.WriteMapId(_mapId));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(job.Status, Is.EqualTo(ProcessingStatus.Complete), job.ErrorMessage);
            Assert.That(job.ProgressPercent, Is.EqualTo(100));
            Assert.That(await context.CampaignMapGalleryIndex.AnyAsync(m => m.Id == _mapId), Is.False);
            Assert.That(await context.CampaignMapGallery.AnyAsync(t => t.CampaignMapGalleryIndexId == _mapId), Is.False);
            Assert.That(await context.CampaignMapStartPositions.AnyAsync(p => p.CampaignMapGalleryIndexId == _mapId), Is.False);
            Assert.That(await context.CampaignMapGalleryResources.AnyAsync(r => r.CampaignMapGalleryId < 100), Is.False);
        }
    }

    [Test, Description("Another map's rows and preview images are untouched, since the purge is scoped to one map.")]
    public async Task ShouldLeaveOtherMapsAloneAsync()
    {
        await ExecuteDeleteAsync(GalleryMapJobQueue.WriteMapId(_mapId));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.CampaignMapGalleryIndex.AnyAsync(m => m.Id == _otherMapId), Is.True);
            Assert.That(await context.CampaignMapGallery.CountAsync(t => t.CampaignMapGalleryIndexId == _otherMapId), Is.EqualTo(2));
            Assert.That(await context.CampaignMapStartPositions.CountAsync(p => p.CampaignMapGalleryIndexId == _otherMapId), Is.EqualTo(1));
            Assert.That(await context.CampaignMapGalleryResources.CountAsync(r => r.CampaignMapGalleryId >= 100), Is.EqualTo(1));
            Assert.That(File.Exists(PreviewPath(_otherMapId, "geography")), Is.True);
            Assert.That(File.Exists(PreviewPath(_otherMapId, "biomes")), Is.True);
        }
    }

    [Test, Description("The map's preview images are deleted with it, so the preview directory does not fill with orphans.")]
    public async Task ShouldDeleteThePreviewImagesAsync()
    {
        Processing job = await ExecuteDeleteAsync(GalleryMapJobQueue.WriteMapId(_mapId));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(File.Exists(PreviewPath(_mapId, "geography")), Is.False);
            Assert.That(File.Exists(PreviewPath(_mapId, "biomes")), Is.False);
            Assert.That(job.Warnings, Is.Null, "Nothing failed to delete.");
        }
    }

    [Test, Description("A preview image already gone is not an error: the rows still go and the job completes.")]
    public async Task ShouldCompleteWhenAPreviewImageIsAlreadyMissingAsync()
    {
        File.Delete(PreviewPath(_mapId, "geography"));

        Processing job = await ExecuteDeleteAsync(GalleryMapJobQueue.WriteMapId(_mapId));

        Assert.That(job.Status, Is.EqualTo(ProcessingStatus.Complete), job.ErrorMessage);
    }

    [Test, Description("A job whose metadata names no map fails loudly rather than quietly doing nothing, because a purge that silently no-ops looks identical to one that worked.")]
    public async Task ShouldMarkTheJobFailedWhenTheMetadataNamesNoMapAsync()
    {
        Processing job = await ExecuteDeleteAsync("{}");

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(job.Status, Is.EqualTo(ProcessingStatus.Failed));
            Assert.That(job.ErrorMessage, Is.Not.Null);
            Assert.That(await context.CampaignMapGalleryIndex.CountAsync(), Is.EqualTo(2), "Nothing should have been deleted.");
        }
    }

    /// <summary>
    /// Runs the executor against a delete job carrying the given metadata, with the job tracked by its own context as the dispatcher hands it over.
    /// </summary>
    private async Task<Processing> ExecuteDeleteAsync(string metadataJson)
    {
        await using AscendantEmpireContext jobContext = await DbFactory.CreateDbContextAsync();

        var job = new Processing
        {
            ProcessType = ProcessType.DeleteGalleryMap,
            Status = ProcessingStatus.Pending,
            StartedAt = DateTime.UtcNow,
            MetadataJson = metadataJson
        };

        jobContext.Processing.Add(job);
        await jobContext.SaveChangesAsync();

        var executor = new GalleryMapDeleteExecutor(jobContext, DbFactory, new NullLogger<GalleryMapDeleteExecutor>());

        await executor.ExecuteAsync(job, CancellationToken.None);

        return job;
    }

    /// <summary>
    /// Adds a two-tile map with a MapResource placement, a start position and both preview images on disk.
    /// </summary>
    private async Task<int> SeedMapAsync(AscendantEmpireContext context, string name, int startTileId, int mapResourceTypeId)
    {
        var index = new CampaignMapGalleryIndex { MapName = name, Width = 2, Height = 1, Status = "Ready", PropertiesJson = "{}" };
        context.CampaignMapGalleryIndex.Add(index);
        await context.SaveChangesAsync();

        CampaignBiome forest = await context.CampaignBiomes.SingleAsync(b => b.BiomeTypeId == BiomeType.Forest);
        CampaignGeography flat = await context.CampaignGeographies.SingleAsync(g => g.CampaignMapGeographyTypeId == CampaignMapGeographyType.Flat);

        for (int x = 0; x < 2; x++)
        {
            context.CampaignMapGallery.Add(new CampaignMapGallery
            {
                CampaignMapGalleryId = startTileId + x,
                CampaignMapGalleryIndexId = index.Id,
                XCoord = x,
                YCoord = 0,
                BiomeTypeId = BiomeType.Forest,
                CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                Biome = forest,
                Geography = flat,
                Index = index
            });
        }

        context.CampaignMapGalleryResources.Add(new CampaignMapGalleryResource { CampaignMapGalleryId = startTileId, MapResourceTypeId = mapResourceTypeId, Slot = CampaignMapGalleryResource.MIN_SLOT });
        context.CampaignMapStartPositions.Add(new CampaignMapStartPosition { CampaignMapGalleryIndexId = index.Id, XCoord = 1, YCoord = 0 });

        index.GeographyMapPath = PreviewPath(index.Id, "geography");
        index.BiomeMapPath = PreviewPath(index.Id, "biomes");
        await File.WriteAllBytesAsync(index.GeographyMapPath, [1]);
        await File.WriteAllBytesAsync(index.BiomeMapPath, [1]);

        await context.SaveChangesAsync();

        return index.Id;
    }

    private string PreviewPath(int mapId, string kind)
    {
        return Path.Combine(_previewDirectory, $"{mapId}_{kind}.png");
    }
}
