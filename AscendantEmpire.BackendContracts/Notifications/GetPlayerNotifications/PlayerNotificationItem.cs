using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.FrontendContracts.Notifications;

namespace AscendantEmpire.BackendContracts.Notifications.GetPlayerNotifications;

/// <inheritdoc cref="IPlayerNotificationItem" />
public record PlayerNotificationItem : IPlayerNotificationItem
{
    public PlayerNotificationType NotificationType { get; init; }

    public InformationCategory Category { get; init; }

    public string Message { get; init; } = string.Empty;

    public int? XCoord { get; init; }

    public int? YCoord { get; init; }

    public int? SubjectPlayerId { get; init; }
}
