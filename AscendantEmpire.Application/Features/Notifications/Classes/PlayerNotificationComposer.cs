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
    /// How many open tiles a line of finds lists before it only counts the rest.
    /// </summary>
    private const int _MAX_LISTED_TILES = 3;

    /// <summary>
    /// Composes one Round's rows, folding the types that declare it.
    /// </summary>
    /// <param name="rows">The Player's rows for the Round being reported on. Finds are listed in the order given; nothing else depends on it.</param>
    /// <param name="displayNamesBySubject">What each row's subject is currently called, as the resolver read it.</param>
    /// <param name="placesByTileId">Where each find's tile is. A find on a tile missing from it is left out.</param>
    /// <returns>The lines to show, ordered by their types' display order.</returns>
    public static IReadOnlyList<ComposedPlayerNotification> Compose(
        IReadOnlyCollection<PlayerNotification> rows,
        IReadOnlyDictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string> displayNamesBySubject,
        IReadOnlyDictionary<int, FindPlace>? placesByTileId = null)
    {
        List<ComposedPlayerNotification> composed = [];

        IEnumerable<IGrouping<PlayerNotificationType, PlayerNotification>> byType = rows
            .Where(row => PlayerNotificationTypeMeta.ByType.ContainsKey(row.NotificationType))
            .GroupBy(row => row.NotificationType);

        foreach (IGrouping<PlayerNotificationType, PlayerNotification> group in byType)
        {
            PlayerNotificationTypeMeta meta = PlayerNotificationTypeMeta.ByType[group.Key];

            if (group.Key == PlayerNotificationType.MapResourceFound)
            {
                foreach (IGrouping<int?, PlayerNotification> finds in group.GroupBy(row => row.SubjectId))
                {
                    AddFindLine(composed, meta, [.. finds], displayNamesBySubject, placesByTileId);
                }

                continue;
            }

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
    /// Adds the line for one MapResourceType's finds, Settlements first and then open tiles, leading to the first place it names.
    /// </summary>
    private static void AddFindLine(
        List<ComposedPlayerNotification> composed,
        PlayerNotificationTypeMeta meta,
        IReadOnlyCollection<PlayerNotification> rows,
        IReadOnlyDictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string> displayNamesBySubject,
        IReadOnlyDictionary<int, FindPlace>? placesByTileId)
    {
        FindPlace[] places = [.. rows
            .Select(row => row.CampaignMapTileId is int tileId ? placesByTileId?.GetValueOrDefault(tileId) : null)
            .OfType<FindPlace>()
            .OrderBy(place => place.NearSettlement is null)];

        if (places.Length == 0 || ResolveName(rows.First(), displayNamesBySubject) is not string name)
        {
            return;
        }

        string[] settlements = [.. places.Select(place => place.NearSettlement).OfType<string>().Distinct()];
        string[] tiles = [.. places.Where(place => place.NearSettlement is null).Select(place => $"({place.Tile.X}, {place.Tile.Y})")];

        List<string> parts = [];

        if (settlements.Length > 0)
        {
            parts.Add($"near {string.Join(", ", settlements)}");
        }

        if (tiles.Length > 0)
        {
            string remainder = tiles.Length > _MAX_LISTED_TILES ? $" and {tiles.Length - _MAX_LISTED_TILES} more" : string.Empty;
            parts.Add($"at {string.Join(", ", tiles.Take(_MAX_LISTED_TILES))}{remainder}");
        }

        composed.Add(new ComposedPlayerNotification(
            PlayerNotificationType.MapResourceFound,
            meta.Category,
            string.Format(CultureInfo.InvariantCulture, meta.SingularFrame, name, string.Join(" and ", parts)),
            SubjectPlayerId: null,
            places[0].Tile));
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
