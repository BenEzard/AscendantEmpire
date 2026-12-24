using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Games;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <summary>
/// <see cref="ITurnRoundService"/> for a Game's Campaign Turn Queue, which also starts the Game.
/// </summary>
/// <remarks>
/// This sits alongside <see cref="ICampaignTurnService"/>, which only ever reads.
/// </remarks>
public interface ICampaignRoundService : ITurnRoundService
{
    /// <summary>
    /// Starts a Game every one of whose Players has been claimed and defined: moves it to
    /// <see cref="GamePlayStatus.InProgress"/> and opens its first Round.
    /// </summary>
    /// <remarks>
    /// Idempotent. A Game that is already past <see cref="GamePlayStatus.AwaitingPlayers"/> is left
    /// exactly as it is and the call still succeeds, so two callers racing on the last definition cannot start the same
    /// Game twice - and a Player re-saving their definition once play has begun cannot restart it.
    /// </remarks>
    /// <param name="context">The database context the changes are written through, including any open transaction.</param>
    /// <param name="gameId">The Game to start.</param>
    /// <param name="cancelToken">Cancellation token.</param>
    Task<ServiceResultBase> StartGameAsync(AscendantEmpireContext context, int gameId, CancellationToken cancelToken = default);
}
