using AscendantEmpire.Application.BackgroundServices;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Options;
using AscendantEmpire.Domain.Entities.BackgroundProcessing;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Processing;
using AscendantEmpire.Domain.Enums.System;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using System.Text.Json;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Game;

/// <summary>
/// Cover for the endpoint side of deleting every game: which games the one job names, and when no job should be queued at all.
/// </summary>
/// <remarks>
/// Tier 2. The handler only reads, inserts one row and writes to a channel; the purge itself is covered by <c>GameDeleteExecutorTests</c>.
/// </remarks>
[TestFixture]
public class InitiateAllGamesDeleteHandlerTests : InMemoryTestBase
{
    private BackgroundProcessingChannel _channel = null!;

    [SetUp]
    public void SetUp()
    {
        _channel = new BackgroundProcessingChannel(Options.Create(new BackgroundProcessingSettings { ChannelCapacity = 10 }));
    }

    [Test, Description("Every game is named on one queued job, so the page has a single processId to poll for the whole delete.")]
    public async Task ShouldQueueOneJobNamingEveryGameAsync()
    {
        int firstGameId = await SeedGameAsync("First");
        int secondGameId = await SeedGameAsync("Second");

        ServiceResult<int> result = await HandleAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        Processing job = await context.Processing.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Created));
            Assert.That(result.SuccessValue, Is.EqualTo(job.ProcessingId));
            Assert.That(job.ProcessType, Is.EqualTo(ProcessType.DeleteGame));
            Assert.That(job.Status, Is.EqualTo(ProcessingStatus.Pending));
            Assert.That(ReadGameIds(job.MetadataJson), Is.EquivalentTo(new[] { firstGameId, secondGameId }));
        }
    }

    [Test, Description("The queued processId reaches the channel, because a job that is only persisted and never enqueued would sit Pending for ever.")]
    public async Task ShouldWriteTheProcessIdToTheChannelWhenTheJobIsQueuedAsync()
    {
        await SeedGameAsync("Doomed");

        ServiceResult<int> result = await HandleAsync();

        bool wasRead = _channel.Reader.TryRead(out int queuedProcessId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(wasRead, Is.True);
            Assert.That(queuedProcessId, Is.EqualTo(result.SuccessValue));
        }
    }

    [Test, Description("With no games at all the answer is 404 rather than a job that would have nothing to do.")]
    public async Task ShouldReturnNotFoundWhenThereAreNoGamesAsync()
    {
        ServiceResult<int> result = await HandleAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
            Assert.That(context.Processing, Is.Empty, "Nothing should have been queued.");
        }
    }

    [Test, Description("A game another unfinished job is already deleting is left off the new job, so the two purges never race over its rows.")]
    public async Task ShouldLeaveOutGamesAlreadyBeingDeletedAsync()
    {
        int busyGameId = await SeedGameAsync("Already going");
        int freeGameId = await SeedGameAsync("Still here");

        await SeedDeleteJobAsync(busyGameId, ProcessingStatus.InProgress);

        ServiceResult<int> result = await HandleAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        Processing job = await context.Processing.SingleAsync(p => p.ProcessingId == result.SuccessValue);

        Assert.That(ReadGameIds(job.MetadataJson), Is.EqualTo(new[] { freeGameId }));
    }

    [Test, Description("When every game is already being deleted there is nothing left to queue, so the answer is 409 rather than an empty job.")]
    public async Task ShouldReturnConflictWhenEveryGameIsAlreadyBeingDeletedAsync()
    {
        int gameId = await SeedGameAsync("Already going");

        await SeedDeleteJobAsync(gameId, ProcessingStatus.Pending);

        ServiceResult<int> result = await HandleAsync();

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Conflict));
    }

    private async Task<ServiceResult<int>> HandleAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var handler = new InitiateAllGamesDeleteHandler(new NullLogger<InitiateAllGamesDeleteHandler>(), context, _channel);

        return await handler.Handle(new InitiateAllGamesDeleteRequest(), CancellationToken.None);
    }

    private async Task<int> SeedGameAsync(string gameName)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var game = new GameIndex
        {
            CampaignMapIndexId = 1,
            GameName = gameName,
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.AwaitingPlayers,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 1,
            BattleMapSize = 30,
            MapWidth = 2,
            MapHeight = 2
        };

        context.GameIndex.Add(game);
        await context.SaveChangesAsync();

        return game.Id;
    }

    private async Task SeedDeleteJobAsync(int gameId, ProcessingStatus status)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Processing.Add(new Processing
        {
            ProcessType = ProcessType.DeleteGame,
            Status = status,
            StartedAt = DateTime.UtcNow,
            MetadataJson = JsonSerializer.Serialize(new Dictionary<string, int[]> { ["gameIds"] = [gameId] })
        });

        await context.SaveChangesAsync();
    }

    /// <summary>Reads the game ids back out of a job's metadata the way the executor will, rather than trusting the writer to have got it right.</summary>
    private static int[]? ReadGameIds(string? metadataJson)
    {
        if (metadataJson is null)
        {
            return null;
        }

        using JsonDocument document = JsonDocument.Parse(metadataJson);

        return document.RootElement.TryGetProperty("gameIds", out JsonElement gameIds) ? gameIds.EnumerateArray().Select(e => e.GetInt32()).ToArray() : null;
    }
}
