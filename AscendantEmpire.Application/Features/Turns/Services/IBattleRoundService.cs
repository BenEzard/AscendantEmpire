namespace AscendantEmpire.Application.Features.Turns.Services;

/// <summary>
/// <see cref="ITurnRoundService"/> for a Battle's Turn Queue.
/// </summary>
/// <remarks>
/// A Player takes a whole Turn: they move any or all of their Forces, or none, then end it. There is no alternation between Players unit by unit. There is no Turn timer yet, so
/// <c>CurrentScheduledTurnEndAt</c> stays null on a battle lane.
/// </remarks>
internal interface IBattleRoundService : ITurnRoundService
{
}
