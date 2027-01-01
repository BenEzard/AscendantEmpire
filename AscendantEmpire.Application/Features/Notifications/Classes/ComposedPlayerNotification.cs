using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.Application.Features.Notifications.Classes;

/// <summary>
/// One line of a Player's digest, with its names already resolved and interpolated.
/// </summary>
/// <remarks>
/// A folding type contributes one of these however many rows it had, and finds one per MapResourceType; any other contributes one per row. The category travels with it so the client can place it
/// in a group without knowing which types belong to which.
/// </remarks>
/// <param name="NotificationType">What the line is about, and the key a later per-Player opt-out filters on.</param>
/// <param name="Category">The group the line appears under.</param>
/// <param name="Message">The sentence as the Player reads it.</param>
/// <param name="SubjectPlayerId">The other Player the line is about, or null when it is about anything else.</param>
/// <param name="Location">Where clicking the line takes the Player, or null when it takes them nowhere.</param>
internal sealed record ComposedPlayerNotification(
    PlayerNotificationType NotificationType,
    InformationCategory Category,
    string Message,
    int? SubjectPlayerId,
    Coord? Location = null);
