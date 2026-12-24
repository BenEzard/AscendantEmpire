using System.Text.RegularExpressions;

using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="TurnServicePipeline{TPipelineProcessInterface}"/>: what the caller is told when a step throws, and what a step leaves behind on the shared context.
/// </summary>
[TestFixture]
internal class TurnServicePipelineTests : InMemoryTestBase
{
    private const string _SENSITIVE_MESSAGE = "Invalid object name 'turns.PlayerTurn'.";

    private sealed class DelegateProcess(int executionOrder, Func<AscendantEmpireContext, Task<string>> process) : IPipelineProcess
    {
        public string ItemName => $"Step {executionOrder}";

        public int ExecutionOrder => executionOrder;

        public Task<string> ProcessAsync(TurnPipelineContextData context) => process(context.SharedDbContext);
    }

    private static TurnPipelineContextData EndOfTurn(AscendantEmpireContext context)
    {
        return new TurnPipelineContextData(TurnPipelineType.EndCampaignTurn, gameId: 1, playerId: 2, currentRoundNumber: 3) { SharedDbContext = context };
    }

    private static PlayerSpottedForce SpottedForce()
    {
        return new PlayerSpottedForce { GameId = 1, PlayerId = 2, UnitInstanceId = 1, SpottedAtRound = 1 };
    }

    [Test, Description("A step that throws answers with a reference found in the log, never the exception, because the end-turn route passes this text to the Player.")]
    public async Task ShouldAnswerWithALoggedReferenceWhenAStepThrowsAsync()
    {
        CapturingLogger<TurnServicePipeline<IPipelineProcess>> logger = new();
        TurnServicePipeline<IPipelineProcess> pipeline = new([new DelegateProcess(1, _ => throw new TimeoutException(_SENSITIVE_MESSAGE))], logger);

        ServiceResultBase result = await pipeline.ProcessPipelineAsync(EndOfTurn(OpenCallersContext()));

        string error = result.Errors.Single();
        Match reference = Regex.Match(error, "Quote reference ([0-9a-f]+) when reporting it");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.InternalServerError));
            Assert.That(error, Does.Not.Contain(_SENSITIVE_MESSAGE).And.Not.Contain(nameof(TimeoutException)));
            Assert.That(reference.Success, Is.True, error);
            Assert.That(logger.Entries.Single(entry => entry.Exception is TimeoutException).Message, Does.Contain(reference.Groups[1].Value));
        }
    }

    [Test, Description("A step reads the row as it now stands, not the copy an earlier step tracked, because steps also write past the change tracker.")]
    public async Task ShouldNotHandAStepTheEntitiesAnEarlierOneTrackedAsync()
    {
        AscendantEmpireContext seedContext = OpenCallersContext();
        PlayerSpottedForce row = SpottedForce();
        seedContext.PlayerSpottedForces.Add(row);
        await seedContext.SaveChangesAsync();

        int roundSeenByLaterStep = 0;

        TurnServicePipeline<IPipelineProcess> pipeline = new(
            [
                new DelegateProcess(1, async context =>
                {
                    await context.PlayerSpottedForces.SingleAsync();

                    // Another context stands in for ExecuteUpdate, which the in-memory provider does not have.
                    row.SpottedAtRound = 2;
                    await seedContext.SaveChangesAsync();

                    return string.Empty;
                }),
                new DelegateProcess(2, async context =>
                {
                    roundSeenByLaterStep = (await context.PlayerSpottedForces.SingleAsync()).SpottedAtRound;

                    return string.Empty;
                })
            ],
            NullLogger<TurnServicePipeline<IPipelineProcess>>.Instance);

        await pipeline.ProcessPipelineAsync(EndOfTurn(OpenCallersContext()));

        Assert.That(roundSeenByLaterStep, Is.EqualTo(2));
    }

    [Test, Description("What a failed step left staged is dropped, so a caller saving on the same context afterwards does not write half of it.")]
    public async Task ShouldDropWhatAFailedStepLeftStagedAsync()
    {
        TurnServicePipeline<IPipelineProcess> pipeline = new(
            [
                new DelegateProcess(1, context =>
                {
                    context.PlayerSpottedForces.Add(SpottedForce());

                    return Task.FromResult("Could not finish.");
                })
            ],
            NullLogger<TurnServicePipeline<IPipelineProcess>>.Instance);

        AscendantEmpireContext callersContext = OpenCallersContext();

        await pipeline.ProcessPipelineAsync(EndOfTurn(callersContext));
        await callersContext.SaveChangesAsync();

        Assert.That(await callersContext.PlayerSpottedForces.AnyAsync(), Is.False);
    }
}
