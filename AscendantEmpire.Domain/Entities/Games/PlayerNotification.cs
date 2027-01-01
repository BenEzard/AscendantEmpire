using AscendantEmpire.Domain.Enums.Notifications;

namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// One thing that changed for a Player while they were not acting — a single entry in the digest their Notifications panel shows.
/// </summary>
/// <remarks>
/// <para>
/// <b>One row per subject, or per subject and tile where there is one.</b> Several technologies becoming available together are several rows, which the read folds into one comma-separated line. That keeps
/// a row's <see cref="CampaignMapTileId"/> unambiguous, which matters for the types that take a Player somewhere when clicked: a folded message covers rows that
/// may hold different tiles, so only a type that declares itself foldable is ever folded. Finds of one MapResourceType share a line too, which leads to the first place it names.
/// </para>
/// <para>
/// <b>No pre-rendered text, and no stored names.</b> The row carries a type and a subject; the sentence is composed when it is read, from the frame the type
/// owns in code and the subject's current catalogue display name. Knowing how to turn a subject into a name therefore lives in one place rather than in every
/// process that raises a notification.
/// </para>
/// <para>
/// <b>No read flag.</b> "What changed" is derived from <see cref="RoundNumber"/>: the panel shows the Round that just closed, so the next Round replaces the
/// digest rather than anything marking it read.
/// </para>
/// <para>
/// <b>Written regardless of any Player preference.</b> A later task lets a Player turn a <see cref="PlayerNotificationType"/> off, and that filters on read. A
/// write that consulted preferences would leave permanent gaps in everything already past when the Player turned the type back on.
/// </para>
/// </remarks>
public class PlayerNotification
{
    /// <summary>
    /// A <c>bigint</c>, because every Player accumulates a row per subject per Round for as long as their Game runs.
    /// </summary>
    public long Id { get; set; }

    public int GameId { get; set; }

    /// <summary>
    /// The Player the notification is addressed to.
    /// </summary>
    public int PlayerId { get; set; }

    /// <summary>
    /// The Round whose change this reports, which is the Round the raising process was running in.
    /// </summary>
    /// <remarks>
    /// The read window compares against this: a Player sees the Round before the one they are in. Stamped rather than read through a Turn, because a notification
    /// is about a Round's outcome and not about whose Turn produced it. A <see cref="PlayerNotificationType.FirstContact"/> is the exception, and is read on the Player's next Turn.
    /// A <see cref="PlayerNotificationType.MapResourceFound"/> made at the start of a Round is stamped with the Round that just closed, so it is read on the Turn that follows.
    /// </remarks>
    public int RoundNumber { get; set; }

    public PlayerNotificationType NotificationType { get; set; }

    /// <summary>
    /// Which catalogue <see cref="SubjectId"/> points at, or null on a notification with no subject.
    /// </summary>
    public PlayerNotificationSubjectType? SubjectType { get; set; }

    /// <summary>
    /// What the notification is about, read against <see cref="SubjectType"/>.
    /// </summary>
    /// <remarks>
    /// Deliberately <b>not</b> a foreign key, for the same reason as <c>TechnologyGrant.TargetId</c>: it points at a different table for each subject type, so
    /// no single constraint could cover it.
    /// </remarks>
    public int? SubjectId { get; set; }

    /// <summary>
    /// Where clicking the notification takes the Player, or null when it takes them nowhere.
    /// </summary>
    /// <remarks>
    /// Only a <see cref="PlayerNotificationType.MapResourceFound"/> sets it, to the tile of the find. Part of the unique key, so one type can be found on several
    /// tiles in a Round.
    /// </remarks>
    public int? CampaignMapTileId { get; set; }
}
