using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.FrontendContracts.Notifications;

/// <summary>
/// One line of a Player's digest: what changed, where it is grouped, and the sentence to show.
/// </summary>
/// <remarks>
/// The sentence arrives composed, unlike an intelligence report's. A notification's wording is fixed and its names come from a catalogue, so there is nothing
/// for the client to phrase; what the client decides is which group the line goes in, from <see cref="Category"/>.
/// </remarks>
public interface IPlayerNotificationItem
{
    PlayerNotificationType NotificationType { get; }

    InformationCategory Category { get; }

    string Message { get; }

    /// <summary>
    /// Where clicking the line takes the Player, or null when it takes them nowhere.
    /// </summary>
    int? XCoord { get; }

    /// <inheritdoc cref="XCoord" />
    int? YCoord { get; }

    /// <summary>
    /// The other Player the line is about, or null when it is about anything else. Clicking the line opens their introduction.
    /// </summary>
    int? SubjectPlayerId { get; }
}
