using AscendantEmpire.FrontendContracts.Notifications;

namespace AscendantEmpire.Application.Features.Notifications.Classes;

/// <inheritdoc cref="IPlayerNotificationFeed" />
public class DTPlayerNotificationFeed : IPlayerNotificationFeed
{
    public required IReadOnlyCollection<IPlayerNotificationItem> Notifications { get; set; }
}
