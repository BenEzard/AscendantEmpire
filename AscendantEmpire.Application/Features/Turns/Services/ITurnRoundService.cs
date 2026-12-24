using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Turns;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <summary>
/// Owns the write side of a Turn Queue, campaign or battle: opening a Round, handing a Turn to a Player, and ending it.
/// </summary>
/// <remarks>
/// Every method joins the transaction the caller has open on the context, or opens and commits one of its own, so a hand-over lands whole or not at all. In a transaction of its own, a hand-over that
/// SQL Server cancels, such as a deadlock victim, is run again. A caller with its own transaction must roll it back when a method fails.
/// </remarks>
public interface ITurnRoundService
{
    /// <summary>
    /// Opens a Round on the Turn Queue and starts the Turn of the Player who leads it.
    /// </summary>
    /// <remarks>
    /// A complete hand-over: on success exactly one active Participant is <see cref="TurnQueueParticipantStatus.TakingTurn"/> and every other active one is
    /// <see cref="TurnQueueParticipantStatus.Pending"/>. Callers do not need to follow it with anything.
    /// </remarks>
    Task<ServiceResultBase> StartRoundAsync(AscendantEmpireContext context, int turnQueueId, int roundNumber, CancellationToken cancelToken = default);

    /// <summary>
    /// Ends the Player's Turn and hands play on: to the next Player in the Round, or, after the last Turn of the Round, into the next Round.
    /// </summary>
    /// <remarks>
    /// Refused when it is not this Player's Turn, or when another request has already ended it. A failure leaves the Turn open, so it can be ended again.
    /// </remarks>
    Task<ServiceResult<EndedTurn>> EndTurnAsync(AscendantEmpireContext context, int turnQueueId, int playerId, CancellationToken cancelToken = default);
}

/// <summary>
/// What ending a Turn led to.
/// </summary>
/// <param name="RoundEnded">Whether it was the last Turn of the Round, so the next Round is now open.</param>
public sealed record EndedTurn(bool RoundEnded);
