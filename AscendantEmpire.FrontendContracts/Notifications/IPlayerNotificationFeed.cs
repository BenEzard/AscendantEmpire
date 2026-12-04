namespace AscendantEmpire.FrontendContracts.Notifications;

/// <summary>
/// A Player's digest: what changed for them in the Round that just closed.
/// </summary>
/// <remarks>
/// Empty in a Game's first Round, and in any Round where nothing happened to the Player. There is no read state — the next Round replaces the digest.
/// </remarks>
public interface IPlayerNotificationFeed
{
    IReadOnlyCollection<IPlayerNotificationItem> Notifications { get; }
}
