using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapGallery.Handlers;
using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.MapGallery;

/// <summary>
/// Pins when <see cref="EnsureCampaignMapPreviewHandler"/> renders a gallery map's preview, and when it serves the stored one.
/// </summary>
[TestFixture]
internal sealed class EnsureCampaignMapPreviewHandlerTests : InMemoryTestBase
{
    /// <summary>
    /// Stands in for a previously stored image. It is not a PNG, so getting it back proves nothing was rendered.
    /// </summary>
    private static readonly byte[] _storedBytes = [1, 2, 3];

    [Test, Description("A preview is served as stored only when both versions match; any mismatch renders once, and the result is then served as stored.")]
    public async Task ShouldRenderOnceWheneverTheStoredPreviewIsNotCurrentAsync([Values] bool isStored, [Values] bool isSourceCurrent, [Values] bool isRendererCurrent)
    {
        int mapId = await RiverMapSeed.SeedAsync(DbFactory);

        if (isStored)
        {
            await StorePreviewAsync(mapId, isSourceCurrent ? 0 : -1, isRendererCurrent ? 0 : -1);
        }

        ServiceResult<CampaignMapPreviewImages> first = await HandleAsync(mapId);
        ServiceResult<CampaignMapPreviewImages> second = await HandleAsync(mapId);

        bool isCurrent = isStored && isSourceCurrent && isRendererCurrent;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.HasSucceeded, Is.True, () => string.Join("; ", first.Errors));
            Assert.That(first.SuccessValue!.BiomePng, isCurrent ? Is.EqualTo(_storedBytes) : Is.Not.EqualTo(_storedBytes));
            Assert.That(first.SuccessValue.GeographyPng, isCurrent ? Is.EqualTo(_storedBytes) : Is.Not.EqualTo(_storedBytes));
            Assert.That(second.SuccessValue!.RenderedAtUtc, Is.EqualTo(first.SuccessValue.RenderedAtUtc), "The second view should not render again.");
        }
    }

    [Test, Description("A map without all its tiles stores nothing, because a partial image would go on being served as current once the map was finished.")]
    public async Task ShouldStoreNothingUnlessTheMapIsCompleteAsync([Values] MapCreationStatus status)
    {
        int mapId = await RiverMapSeed.SeedAsync(DbFactory);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            (await context.CampaignMapGalleryIndex.SingleAsync()).CreationStatus = status;
            await context.SaveChangesAsync();
        }

        ServiceResult<CampaignMapPreviewImages> result = await HandleAsync(mapId);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        bool isComplete = status == MapCreationStatus.Complete;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.EqualTo(isComplete));
            Assert.That(await verify.CampaignMapPreview.AnyAsync(), Is.EqualTo(isComplete));
        }
    }

    private Task<ServiceResult<CampaignMapPreviewImages>> HandleAsync(int mapId)
    {
        EnsureCampaignMapPreviewHandler handler = new(DbFactory, new NullLogger<EnsureCampaignMapPreviewHandler>());
        return handler.Handle(new EnsureCampaignMapPreviewRequest(mapId), CancellationToken.None);
    }

    private async Task StorePreviewAsync(int mapId, int sourceVersionOffset, int rendererVersionOffset)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        CampaignMapGalleryIndex map = await context.CampaignMapGalleryIndex.SingleAsync(index => index.Id == mapId);

        context.CampaignMapPreview.Add(new CampaignMapPreview
        {
            CampaignMapGalleryIndexId = mapId,
            GeographyPng = _storedBytes,
            BiomePng = _storedBytes,
            RenderedAtUtc = DateTime.UtcNow.AddDays(-1),
            SourcePreviewVersion = map.PreviewVersion + sourceVersionOffset,
            RendererVersion = MapPreviewRenderer.RENDERER_VERSION + rendererVersionOffset
        });

        await context.SaveChangesAsync();
    }
}
