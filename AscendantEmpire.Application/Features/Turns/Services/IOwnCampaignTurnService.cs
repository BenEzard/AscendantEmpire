using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <summary>
/// Decides whether a Player may give an order now, by whether the open Campaign Turn is their own.
/// </summary>
/// <remarks>
/// The toolbar offers actions without checking whose Turn it is, so every handler that writes an order has to ask here. Membership of the Game is not
/// checked; that is <see cref="ICampaignTurnAccessService"/>'s job.
/// </remarks>
internal interface IOwnCampaignTurnService
{
    /// <summary>
    /// Returns the Player's open Turn, or a refusal ready to show them.
    /// </summary>
    /// <param name="action">What the Player is trying to do, worded to follow "you cannot", such as "cancel this".</param>
    /// <returns>
    /// Forbidden during another Player's Turn, and a generic failure when no Turn is in progress or the Player's Turn has no open Player Turn to record against.
    /// </returns>
    Task<ServiceResult<OwnCampaignTurn>> GetOwnCampaignTurnAsync(int gameId, int playerId, string action, CancellationToken cancelToken);
}

/// <summary>
/// The requesting Player's open Turn, as an order needs it to stamp its records.
/// </summary>
internal sealed record OwnCampaignTurn(int PlayerTurnId, int RoundNumber);
