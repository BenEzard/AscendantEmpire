using System.Text.RegularExpressions;

using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="TurnServicePipeline{TPipelineProcessInterface}"/>: what the caller is told when a step throws.
/// </summary>
[TestFixture]
internal class TurnServicePipelineTests
{
    private const string _SENSITIVE_MESSAGE = "Invalid object name 'turns.PlayerTurn'.";

    private sealed class ThrowingProcess : IPipelineProcess
    {
        public string ItemName => "Throwing Step";

        public int ExecutionOrder => 1;

        public Task<string> ProcessAsync(TurnPipelineContextData context) => throw new TimeoutException(_SENSITIVE_MESSAGE);
    }

    [Test, Description("A step that throws answers with a reference found in the log, never the exception, because the end-turn route passes this text to the Player.")]
    public async Task ShouldAnswerWithALoggedReferenceWhenAStepThrowsAsync()
    {
        CapturingLogger<TurnServicePipeline<IPipelineProcess>> logger = new();
        TurnServicePipeline<IPipelineProcess> pipeline = new([new ThrowingProcess()], logger);

        ServiceResultBase result = await pipeline.ProcessPipelineAsync(new TurnPipelineContextData(TurnPipelineType.EndCampaignTurn, gameId: 1, playerId: 2, currentRoundNumber: 3));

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
}
