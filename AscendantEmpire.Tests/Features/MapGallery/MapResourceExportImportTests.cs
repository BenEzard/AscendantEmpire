using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;

using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapGallery.Classes.Export;
using AscendantEmpire.Application.Features.Maps.MapGallery.Executors;
using AscendantEmpire.Application.Options;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;
using AscendantEmpire.Tests.Features.Maps.MapResources;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AscendantEmpire.Tests.Features.MapGallery;

/// <summary>
/// MapResource placements through export and import: that they survive a round trip, that a document without them still imports, and that one the catalogue
/// cannot hold is skipped with a warning.
/// </summary>
/// <remarks>
/// Containerised tier, because <see cref="MapImportExecutor"/> allocates tile ids inside an explicit transaction — see <c>docs/testing.md</c>.
/// </remarks>
internal sealed class MapResourceExportImportTests : SqlServerTestBase
{
    private const int _FIRST_TILE_ID = 500;

    private string _tempDirectory = null!;
    private MapResourceTestCatalogue _catalogue = null!;
    private int _sourceIndexId;

    [SetUp]
    public async Task SeedMapAsync()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "AscendantEmpireTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        // Every catalogue type has a Forest habitat and none has a Woodland one.
        _catalogue = await MapResourceTestSeed.SeedCatalogueAsync(context);
        await MapResourceTestSeed.EnsureBiomeAsync(context, BiomeType.Woodland);
        await MapResourceTestSeed.EnsureGeographyAsync(context, CampaignMapGeographyType.Flat);

        CampaignMapGalleryIndex index = new() { MapName = "Resource Source", Width = 2, Height = 2, Status = "Ready", PropertiesJson = "{}", CampaignMapOffsetId = _FIRST_TILE_ID };
        context.CampaignMapGalleryIndex.Add(index);
        await context.SaveChangesAsync();
        _sourceIndexId = index.Id;

        // Forest, except for Woodland at (1, 1).
        for (int relativeId = 0; relativeId < 4; relativeId++)
        {
            context.CampaignMapGallery.Add(new CampaignMapGallery
            {
                CampaignMapGalleryId = _FIRST_TILE_ID + relativeId,
                CampaignMapGalleryIndexId = index.Id,
                XCoord = relativeId % 2,
                YCoord = relativeId / 2,
                BiomeTypeId = relativeId == 3 ? BiomeType.Woodland : BiomeType.Forest,
                CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                Biome = null!,
                Geography = null!,
                Index = null!
            });
        }

        context.CampaignMapGalleryResources.AddRange(
            new CampaignMapGalleryResource { CampaignMapGalleryId = _FIRST_TILE_ID, MapResourceTypeId = _catalogue.BerryTypeId, Slot = 1, InitialQuantity = 250_000 },
            new CampaignMapGalleryResource { CampaignMapGalleryId = _FIRST_TILE_ID, MapResourceTypeId = _catalogue.WoodTypeId, Slot = 2, MapResourceDistributionScenarioId = _catalogue.ScenarioId },
            new CampaignMapGalleryResource { CampaignMapGalleryId = _FIRST_TILE_ID + 2, MapResourceTypeId = _catalogue.CoalTypeId, Slot = 2 });

        await context.SaveChangesAsync();
    }

    [TearDown]
    public void TearDownTempDirectory()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    [Test, Description("Placements come back on the same tiles and slots with their quantity and pinned scenario, and nothing is reported as skipped.")]
    public async Task RoundTripPreservesPlacementsAsync()
    {
        Processing import = await ImportAsync(await ExportAsync());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(import.Warnings, Is.Null);
            Assert.That(await ReadPlacementsAsync(import), Is.EqualTo(new (int, int, byte, int, long?, int?)[]
            {
                (0, 0, 1, _catalogue.BerryTypeId, 250_000, null),
                (0, 0, 2, _catalogue.WoodTypeId, null, _catalogue.ScenarioId),
                (0, 1, 2, _catalogue.CoalTypeId, null, null)
            }));
        }
    }

    [Test, Description("The export names types by code and scenarios by number, which is what lets it into a database whose ids differ.")]
    public async Task ExportNamesTypesByCodeAndScenariosByNumberAsync()
    {
        MapExportDocument document = (await ExportAsync()).Deserialize<MapExportDocument>()!;

        Assert.That(
            document.MapResources.Select(r => (r.RelativeId, r.Slot, r.MapResourceTypeCode, r.InitialQuantity, r.DistributionScenarioNumber)),
            Is.EqualTo(new (int, byte, string, int?, int?)[]
            {
                (0, 1, "TestBerry", 250, null),
                (0, 2, "TestWood", null, 1),
                (2, 2, "TestCoal", null, null)
            }));
    }

    [Test, Description("An export written before placements were carried has no section for them, and still imports.")]
    public async Task ADocumentWithNoMapResourcesSectionStillImportsAsync()
    {
        JsonObject document = await ExportAsync();
        document.Remove(nameof(MapExportDocument.MapResources));

        Processing import = await ImportAsync(document);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(import.Warnings, Is.Null);
            Assert.That(await ReadPlacementsAsync(import), Is.Empty);
        }
    }

    [Test, Description("A placement this database cannot hold is skipped with a warning saying why, without taking the good ones or the import down with it.")]
    [TestCase(0, 2, "Unheard", null, null, "no such MapResourceType")]
    [TestCase(0, 2, "TestWood", null, 99, "no scenario 99")]
    [TestCase(3, 1, "TestBerry", null, null, "no habitat")]
    [TestCase(0, 2, "TestCoal", 5, null, "single quantity")]
    [TestCase(0, 2, "TestBerry", null, null, "already has it")]
    [TestCase(0, 1, "TestCoal", null, null, "slot is already taken")]
    [TestCase(0, 3, "TestCoal", null, null, "slot 3 does not exist")]
    [TestCase(99, 1, "TestBerry", null, null, "no such tile")]
    public async Task ShouldSkipWithAWarningWhenAPlacementCannotBeHeldAsync(int relativeId, int slot, string code, int? quantity, int? scenarioNumber, string expectedReason)
    {
        JsonObject document = await ExportAsync();
        document[nameof(MapExportDocument.MapResources)] = JsonSerializer.SerializeToNode(new[]
        {
            new MapExportMapResource { RelativeId = 0, Slot = 1, MapResourceTypeCode = "TestBerry" },
            new MapExportMapResource { RelativeId = relativeId, Slot = (byte)slot, MapResourceTypeCode = code, InitialQuantity = quantity, DistributionScenarioNumber = scenarioNumber }
        });

        Processing import = await ImportAsync(document);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(import.Warnings, Has.Count.EqualTo(1));
            Assert.That(import.Warnings, Has.One.Contains(expectedReason));
            Assert.That(await ReadPlacementsAsync(import), Is.EqualTo(new (int, int, byte, int, long?, int?)[] { (0, 0, 1, _catalogue.BerryTypeId, null, null) }));
        }
    }

    [Test, Description("A type missing from the catalogue is reported once for all its tiles, so a wooded map does not bury the reader in warnings.")]
    public async Task ShouldReportOneWarningPerTypeAndReasonAsync()
    {
        JsonObject document = await ExportAsync();
        document[nameof(MapExportDocument.MapResources)] = JsonSerializer.SerializeToNode(
            Enumerable.Range(0, 3).Select(relativeId => new MapExportMapResource { RelativeId = relativeId, Slot = 1, MapResourceTypeCode = "Unheard" }));

        Processing import = await ImportAsync(document);

        Assert.That(import.Warnings, Has.Count.EqualTo(1));
        Assert.That(import.Warnings![0], Does.Contain("(0,0), (1,0), (0,1)"));
    }

    private async Task<List<(int X, int Y, byte Slot, int TypeId, long? Quantity, int? ScenarioId)>> ReadPlacementsAsync(Processing import)
    {
        int indexId = int.Parse(import.ResultReference!);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Dictionary<int, CampaignMapGallery> tiles = await context.CampaignMapGallery.AsNoTracking()
            .Where(tile => tile.CampaignMapGalleryIndexId == indexId)
            .ToDictionaryAsync(tile => tile.CampaignMapGalleryId);

        List<CampaignMapGalleryResource> placements = await context.CampaignMapGalleryResources.AsNoTracking()
            .Where(placement => tiles.Keys.Contains(placement.CampaignMapGalleryId))
            .OrderBy(placement => placement.CampaignMapGalleryId)
            .ThenBy(placement => placement.Slot)
            .ToListAsync();

        return [.. placements.Select(placement => (
            tiles[placement.CampaignMapGalleryId].XCoord,
            tiles[placement.CampaignMapGalleryId].YCoord,
            placement.Slot,
            placement.MapResourceTypeId,
            placement.InitialQuantity,
            placement.MapResourceDistributionScenarioId))];
    }

    private async Task<JsonObject> ExportAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Processing processing = await AddProcessingAsync(context, ProcessType.ExportGalleryMap, new { mapGalleryIndexId = _sourceIndexId });

        MapExportExecutor exporter = new(context, Options.Create(new ExportSettings { TempDirectory = _tempDirectory }), new NullLogger<MapExportExecutor>());
        await exporter.ExecuteAsync(processing, CancellationToken.None);

        Assert.That(processing.Status, Is.EqualTo(ProcessingStatus.Complete), () => processing.ErrorMessage ?? "export failed");

        using ZipArchive archive = ZipFile.OpenRead(processing.ResultReference!);
        await using Stream entryStream = archive.GetEntry("export.json")!.Open();

        return (await JsonNode.ParseAsync(entryStream))!.AsObject();
    }

    /// <summary>
    /// Imports the document and returns its completed Processing record as the database holds it.
    /// </summary>
    private async Task<Processing> ImportAsync(JsonObject document)
    {
        string zipPath = Path.Combine(_tempDirectory, "import.zip");

        using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            await using Stream entryStream = archive.CreateEntry("export.json").Open();
            await JsonSerializer.SerializeAsync(entryStream, document);
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Processing processing = await AddProcessingAsync(context, ProcessType.ImportGalleryMap, new { importZipPath = zipPath });

        BackgroundProcessingChannel channel = new(Options.Create(new BackgroundProcessingSettings()));
        MapImportExecutor importer = new(context, channel, new NullLogger<MapImportExecutor>());
        await importer.ExecuteAsync(processing, CancellationToken.None);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        Processing persisted = await verify.Processing.AsNoTracking().SingleAsync(p => p.ProcessingId == processing.ProcessingId);

        Assert.That(persisted.Status, Is.EqualTo(ProcessingStatus.Complete), () => persisted.ErrorMessage ?? "import failed");

        return persisted;
    }

    private static async Task<Processing> AddProcessingAsync(AscendantEmpireContext context, ProcessType processType, object metadata)
    {
        Processing processing = new()
        {
            ProcessType = processType,
            Status = ProcessingStatus.Pending,
            StartedAt = DateTime.UtcNow,
            MetadataJson = JsonSerializer.Serialize(metadata)
        };

        context.Processing.Add(processing);
        await context.SaveChangesAsync();

        return processing;
    }
}
