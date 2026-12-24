using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <summary>
/// Owns the write side of a Battle's Turn Queue: opening a Round, handing a Turn to a Player, and ending it.
/// </summary>
/// <remarks>
/// <para>
/// The battle counterpart of <see cref="ICampaignRoundService"/>, addressed by the Battle's Turn Queue id rather than by Game. A Player takes a whole Turn: they move any or all of their Forces,
/// or none, then end it. There is no alternation between Players unit by unit.
/// </para>
/// <para>
/// Every method takes the caller's <see cref="AscendantEmpireContext"/>, so the work joins whatever transaction the caller has open. There is no Turn timer yet, so
/// <c>CurrentScheduledTurnEndAt</c> stays null on a battle lane.
/// </para>
/// </remarks>
internal interface IBattleRoundService
{
    /// <summary>
    /// Opens a Round on the Battle's lane and starts the Turn of the Player who leads it.
    /// </summary>
    /// <remarks>
    /// A complete hand-over: on success exactly one active Participant is <see cref="TurnQueueParticipantStatus.TakingTurn"/> and every other active one is
    /// <see cref="TurnQueueParticipantStatus.Pending"/>.
    /// </remarks>
    Task<ServiceResultBase> StartRoundAsync(AscendantEmpireContext context, int turnQueueId, int roundNumber, CancellationToken cancelToken = default);

    /// <summary>
    /// Ends the Player's Turn on the Battle's lane and hands play on: to the next Player in the Round, or, after the last Turn of the Round, into the next Round.
    /// </summary>
    /// <remarks>
    /// Joins the caller's transaction, or opens and commits one of its own, so the hand-over lands whole or not at all. Refused when it is not this Player's Turn.
    /// </remarks>
    Task<ServiceResultBase> EndTurnAsync(AscendantEmpireContext context, int turnQueueId, int playerId, CancellationToken cancelToken = default);
}
