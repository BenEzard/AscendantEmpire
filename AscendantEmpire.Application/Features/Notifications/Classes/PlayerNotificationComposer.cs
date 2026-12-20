using System.Globalization;

using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Notifications;

namespace AscendantEmpire.Application.Features.Notifications.Classes;

/// <summary>
/// Turns a Round's notification rows into the lines a Player reads.
/// </summary>
/// <remarks>
/// <para>
/// Pure: rows in, resolved names in, sentences out. Nothing here touches the database, which is what lets the frames and the folding be pinned without one.
/// </para>
/// <para>
/// A name that does not resolve is dropped from its line, and a line left with no names is dropped entirely. The sibling resolver for technology grants
/// deliberately surfaces a dangling target instead, but that serves a catalogue-inspection view where the reader wants to see the breakage; this is a news
/// line, where naming something "(unknown)" is noise.
/// </para>
/// </remarks>
internal static class PlayerNotificationComposer
{
    /// <summary>
    /// Composes one Round's rows, folding the types that declare it.
    /// </summary>
    /// <param name="rows">The Player's rows for the Round being reported on, in any order.</param>
    /// <param name="displayNamesBySubject">What each row's subject is currently called, as the resolver read it.</param>
    /// <returns>The lines to show, ordered by their types' display order.</returns>
    public static IReadOnlyList<ComposedPlayerNotification> Compose(
        IReadOnlyCollection<PlayerNotification> rows,
        IReadOnlyDictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string> displayNamesBySubject)
    {
        List<ComposedPlayerNotification> composed = [];

        IEnumerable<IGrouping<PlayerNotificationType, PlayerNotification>> byType = rows
            .Where(row => PlayerNotificationTypeMeta.ByType.ContainsKey(row.NotificationType))
            .GroupBy(row => row.NotificationType);

        foreach (IGrouping<PlayerNotificationType, PlayerNotification> group in byType)
        {
            PlayerNotificationTypeMeta meta = PlayerNotificationTypeMeta.ByType[group.Key];

            if (meta.Folds)
            {
                AddLine(composed, group.Key, meta, [.. group], displayNamesBySubject);

                continue;
            }

            foreach (PlayerNotification row in group)
            {
                AddLine(composed, group.Key, meta, [row], displayNamesBySubject);
            }
        }

        return [.. composed.OrderBy(notification => PlayerNotificationTypeMeta.ByType[notification.NotificationType].DisplayOrder)];
    }

    /// <summary>
    /// Adds one line covering the given rows, or nothing when none of their subjects resolved.
    /// </summary>
    private static void AddLine(
        List<ComposedPlayerNotification> composed,
        PlayerNotificationType notificationType,
        PlayerNotificationTypeMeta meta,
        IReadOnlyCollection<PlayerNotification> rows,
        IReadOnlyDictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string> displayNamesBySubject)
    {
        // Ordered by name rather than by row, so one Round's line reads the same however the rows came back. Distinct because two rows of one type could name
        // the same subject only through a defect, and a repeated name in the sentence is worse than a silently collapsed one.
        string[] names = [.. rows
            .Select(row => ResolveName(row, displayNamesBySubject))
            .Where(name => name is not null)
            .Select(name => name!)
            .Distinct()
            .OrderBy(name => name, StringComparer.Ordinal)];

        if (names.Length == 0)
        {
            return;
        }

        string frame = names.Length == 1 ? meta.SingularFrame : meta.PluralFrame;

        // A line covering several rows has no single Player to open.
        int? subjectPlayerId = rows.Count == 1 && rows.First() is { SubjectType: PlayerNotificationSubjectType.Player } only ? only.SubjectId : null;

        composed.Add(new ComposedPlayerNotification(
            notificationType,
            meta.Category,
            string.Format(CultureInfo.InvariantCulture, frame, string.Join(", ", names)),
            subjectPlayerId));
    }

    /// <summary>
    /// What a row's subject is called, or null when it has no subject or the subject no longer resolves.
    /// </summary>
    private static string? ResolveName(
        PlayerNotification row,
        IReadOnlyDictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string> displayNamesBySubject)
    {
        if (row.SubjectType is not PlayerNotificationSubjectType subjectType || row.SubjectId is not int subjectId)
        {
            return null;
        }

        return displayNamesBySubject.TryGetValue((subjectType, subjectId), out string? displayName) ? displayName : null;
    }
}
