using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;

public sealed record TurnPipelineContextData
{
    public TurnPipelineType PipelineType { get; set; }
    public int GameId { get; init; }

    /// <summary>
    /// PlayerId is optional because some pipeline processes may be game-level and not specific to a single player's turn (i.e. Round) 
    /// </summary>
    public int? PlayerId { get; init; }

    public int CurrentRoundNumber { get; init; }

    /// <summary>
    /// The <c>turns.PlayerTurn</c> the pipeline is running inside, when the pipeline is Turn-scoped.
    /// </summary>
    /// <remarks>
    /// <c>Null</c> for the Round-scoped pipelines, which are not inside anybody's Turn.
    /// </remarks>
    public int? PlayerTurnId { get; init; }

    /// <summary>
    /// The Battle a battle pipeline acts on: a battle pipeline is scoped to one Battle, not the whole Game.
    /// </summary>
    /// <remarks>
    /// <c>Null</c> for the campaign pipelines.
    /// </remarks>
    public int? BattleId { get; init; }

    /// <summary>
    /// The Battle's own <c>turns.TurnQueue</c>, carried alongside <see cref="BattleId"/> so a process need not look the lane up.
    /// </summary>
    /// <remarks>
    /// <c>Null</c> for the campaign pipelines.
    /// </remarks>
    public int? TurnQueueId { get; init; }

    /// <summary>
    /// The caller's database context, which every process reads and writes through, so its work commits or rolls back with the caller's transaction when there is one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A process saves its own changes, and must not dispose the context. One that needs several saves to land together joins the caller's transaction, or opens its own if there is none.
    /// </para>
    /// <para>
    /// The pipeline clears the change tracker after each process, so the caller must have nothing unsaved on it when the pipeline starts.
    /// </para>
    /// </remarks>
    public required AscendantEmpireContext SharedDbContext { get; init; }

    public TurnPipelineContextData(TurnPipelineType pipelineType, int gameId, int currentRoundNumber)
    {
        PipelineType = pipelineType;
        GameId = gameId;
        PlayerId = null;
        CurrentRoundNumber = currentRoundNumber;
    }

    public TurnPipelineContextData(TurnPipelineType pipelineType, int gameId, int playerId, int currentRoundNumber)
    {
        PipelineType = pipelineType;
        GameId = gameId;
        PlayerId = playerId;
        CurrentRoundNumber = currentRoundNumber;
    }
}
