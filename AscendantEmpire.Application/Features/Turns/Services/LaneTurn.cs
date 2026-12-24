namespace AscendantEmpire.Application.Features.Turns.Services;

/// <summary>
/// One Player's Turn on a campaign or battle lane, as <see cref="ITurnRoundService"/> resolves it.
/// </summary>
/// <remarks>
/// <see cref="BattleId"/> is null on the campaign lane. <see cref="PlayerTurnId"/> is null for a Turn that has not started yet, because its <c>turns.PlayerTurn</c> row is only inserted when the
/// Turn opens.
/// </remarks>
internal sealed record LaneTurn(int GameId, int? BattleId, int TurnQueueId, int TurnQueueParticipantId, int PlayerId, int TurnOrder, int RoundNumber, int? PlayerTurnId);
