using System.Text.Json;
using System.Text.RegularExpressions;

using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Authentication.Services;
using AscendantEmpire.Application.Features.DatabaseSeeding.Executors;
using AscendantEmpire.Application.Features.DatabaseSeeding.Steps;
using AscendantEmpire.Application.Features.Game.Executors;
using AscendantEmpire.Application.Features.Maps.MapGallery.Executors;
using AscendantEmpire.Application.Features.UnitComponents.Executors;
using AscendantEmpire.Application.Options;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;

using Microsoft.Extensions.Options;

using NSubstitute;

namespace AscendantEmpire.Tests.Features.BackgroundProcessing;

/// <summary>
/// Pins what each background job records when it fails, which <c>GET /system/status</c> then shows to the caller.
/// </summary>
/// <remarks>
/// On the in-memory tier: every job here fails before it reaches anything only SQL Server can do.
/// </remarks>
[TestFixture]
internal class ProcessExecutorFailureTests : InMemoryTestBase
{
    private string _stagedFilePath = null!;

    [SetUp]
    public void SetUp()
    {
        _stagedFilePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.zip");
    }

    [TearDown]
    public void TearDown()
    {
        File.Delete(_stagedFilePath);
    }

    private string StagedFileMetadata => JsonSerializer.Serialize(new { importZipPath = _stagedFilePath });

    private async Task<string?> RunToFailureAsync<TExecutor>(
        Func<AscendantEmpireContext, CapturingLogger<TExecutor>, IProcessExecutor> build,
        CapturingLogger<TExecutor> logger,
        string? metadataJson = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        IProcessExecutor executor = build(context, logger);

        Processing processing = new()
        {
            ProcessType = executor.ProcessType,
            Status = ProcessingStatus.Pending,
            StartedAt = DateTime.UtcNow,
            MetadataJson = metadataJson
        };

        context.Processing.Add(processing);
        await context.SaveChangesAsync();

        await executor.ExecuteAsync(processing, CancellationToken.None);

        Assert.That(processing.Status, Is.EqualTo(ProcessingStatus.Failed));

        return processing.ErrorMessage;
    }

    private async Task AssertRecordsOnlyALoggedReferenceAsync<TExecutor>(
        Func<AscendantEmpireContext, CapturingLogger<TExecutor>, IProcessExecutor> build,
        string? metadataJson = null)
    {
        CapturingLogger<TExecutor> logger = new();

        string? errorMessage = await RunToFailureAsync(build, logger, metadataJson);

        Match reference = Regex.Match(errorMessage ?? string.Empty, @"^An unexpected error occurred\. Quote reference ([0-9a-f]+) when reporting it\.$");

        Assert.That(reference.Success, Is.True, $"Recorded: {errorMessage}");
        Assert.That(logger.Entries.Single(entry => entry.Exception is not null).Message, Does.Contain(reference.Groups[1].Value));
    }

    [Test, Description("A map export that fails unexpectedly records a reference found in the log, not the exception's message.")]
    public async Task ShouldRecordOnlyAReferenceWhenAMapExportFailsAsync()
    {
        await AssertRecordsOnlyALoggedReferenceAsync<MapExportExecutor>((context, logger) => new MapExportExecutor(context, Options.Create(new ExportSettings()), logger));
    }

    [Test, Description("A map preview render that fails unexpectedly records a reference found in the log, not the exception's message.")]
    public async Task ShouldRecordOnlyAReferenceWhenAMapPreviewFailsAsync()
    {
        await AssertRecordsOnlyALoggedReferenceAsync<RenderCampaignMapPreviewExecutor>(
            (context, logger) => new RenderCampaignMapPreviewExecutor(context, Options.Create(new MapGenerationSettings()), logger));
    }

    [Test, Description("A catalogue export that fails unexpectedly records a reference found in the log, not the exception's message.")]
    public async Task ShouldRecordOnlyAReferenceWhenACatalogueExportFailsAsync()
    {
        await AssertRecordsOnlyALoggedReferenceAsync<CatalogueExportExecutor>((context, logger) => new CatalogueExportExecutor(context, Options.Create(new ExportSettings()), logger));
    }

    [Test, Description("A game delete that fails unexpectedly records a reference found in the log, not the exception's message.")]
    public async Task ShouldRecordOnlyAReferenceWhenAGameDeleteFailsAsync()
    {
        await AssertRecordsOnlyALoggedReferenceAsync<GameDeleteExecutor>(
            (context, logger) => new GameDeleteExecutor(context, DbFactory, Substitute.For<IRefreshSessionService>(), logger));
    }

    [Test, Description("A map import whose staged file has gone records a reference, where the exception's message would name a path on the server.")]
    public async Task ShouldRecordOnlyAReferenceWhenTheStagedMapIsMissingAsync()
    {
        await AssertRecordsOnlyALoggedReferenceAsync<MapImportExecutor>(
            (context, logger) => new MapImportExecutor(context, Substitute.For<IBackgroundProcessingChannel>(), logger),
            StagedFileMetadata);
    }

    [Test, Description("A catalogue import whose staged file has gone records a reference, where the exception's message would name a path on the server.")]
    public async Task ShouldRecordOnlyAReferenceWhenTheStagedCatalogueIsMissingAsync()
    {
        await AssertRecordsOnlyALoggedReferenceAsync<CatalogueImportExecutor>(
            (context, logger) => new CatalogueImportExecutor(context, Substitute.For<IMediator>(), logger),
            StagedFileMetadata);
    }

    [Test, Description("A seed step that throws records a reference found in the log, not the exception's message.")]
    public async Task ShouldRecordOnlyAReferenceWhenASeedStepThrowsAsync()
    {
        StubSeedStep step = new(_ => throw new TimeoutException("Login failed for user 'sa'."));

        await AssertRecordsOnlyALoggedReferenceAsync<DatabaseSeedExecutor>((context, logger) => new DatabaseSeedExecutor(context, Substitute.For<IMediator>(), [step], logger));
    }

    [Test, Description("A seed step whose handler refused the data still says why, because those errors are written for the person running the seed.")]
    public async Task ShouldRecordTheHandlersErrorsWhenASeedStepIsRefusedAsync()
    {
        IMediator mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<IRequest<ServiceResultBase>>(), Arg.Any<CancellationToken>()).Returns(ServiceResultBase.Fail("Biome name is required."));

        StubSeedStep step = new(m => SeedStepDispatch.SendAsync(m, "Biomes", new StubRequest(), CancellationToken.None));

        string? errorMessage = await RunToFailureAsync((context, logger) => new DatabaseSeedExecutor(context, mediator, [step], logger), new CapturingLogger<DatabaseSeedExecutor>());

        Assert.That(errorMessage, Does.Contain("Biome name is required."));
    }

    [Test, Description("Uploading something that is not a zip as a map says so, because that is the author's to fix and a reference would not tell them.")]
    public async Task ShouldSayTheFileIsUnreadableWhenAMapImportIsNotAZipAsync()
    {
        await File.WriteAllTextAsync(_stagedFilePath, "not a zip");

        string? errorMessage = await RunToFailureAsync(
            (context, logger) => new MapImportExecutor(context, Substitute.For<IBackgroundProcessingChannel>(), logger),
            new CapturingLogger<MapImportExecutor>(),
            StagedFileMetadata);

        Assert.That(errorMessage, Is.EqualTo("The uploaded file is not a readable map export."));
    }

    [Test, Description("Uploading something that is not a zip as a catalogue says so, because that is the author's to fix and a reference would not tell them.")]
    public async Task ShouldSayTheFileIsUnreadableWhenACatalogueImportIsNotAZipAsync()
    {
        await File.WriteAllTextAsync(_stagedFilePath, "not a zip");

        string? errorMessage = await RunToFailureAsync(
            (context, logger) => new CatalogueImportExecutor(context, Substitute.For<IMediator>(), logger),
            new CapturingLogger<CatalogueImportExecutor>(),
            StagedFileMetadata);

        Assert.That(errorMessage, Is.EqualTo("The uploaded file is not a readable catalogue export."));
    }

    private sealed record StubRequest : IRequest<ServiceResultBase>;

    private sealed class StubSeedStep(Func<IMediator, Task> run) : ISeedStep
    {
        public SeedTarget Target => Enum.GetValues<SeedTarget>()[0];

        public SeedTargetGroup Group => default;

        public string DisplayName => "Stub";

        public string Description => "Stub";

        public IReadOnlyCollection<SeedTarget> DependsOn => [];

        public int SortOrder => 0;

        public int ItemCount => 0;

        public async Task<string> ExecuteAsync(IMediator mediator, CancellationToken cancellationToken)
        {
            await run(mediator);

            return string.Empty;
        }
    }
}
