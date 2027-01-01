using AscendantEmpire.Application.Features.Notifications.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.Tests.Features.Notifications;

/// <summary>
/// Tests the sentences a Round's notification rows are composed into.
/// </summary>
/// <remarks>
/// <para>
/// No database. The composer takes rows and a dictionary of resolved names and returns text, so everything worth pinning here — the frames, the pluralisation,
/// the folding and what happens to a subject that resolves to nothing — needs no infrastructure at all.
/// </para>
/// <para>
/// This is where most of the feature's value sits. The frames are the only thing a Player actually reads, and folding is the whole point of the ticket.
/// </para>
/// </remarks>
[TestFixture]
internal class PlayerNotificationComposerTests
{
    private const int _POTTERY_ID = 1;
    private const int _BRONZE_WORKING_ID = 2;
    private const int _ROUND_NUMBER = 5;

    [Test, Description("One technology reads in the singular, because 'New Technologies are available' over a single name reads as a bug to a Player.")]
    public void ShouldUseSingularFrameWhenOneName()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = PlayerNotificationComposer.Compose(
            [Row(PlayerNotificationType.TechnologiesAvailable, _POTTERY_ID)],
            Names((_POTTERY_ID, "Pottery")));

        Assert.That(composed.Single().Message, Is.EqualTo("New Technology is available for research: Pottery"));
    }

    [Test, Description("Several technologies of one type fold into one comma-separated line, which is the single notification the ticket asks for.")]
    public void ShouldFoldIntoOneLineWhenSeveralNames()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = PlayerNotificationComposer.Compose(
            [Row(PlayerNotificationType.TechnologiesAvailable, _POTTERY_ID), Row(PlayerNotificationType.TechnologiesAvailable, _BRONZE_WORKING_ID)],
            Names((_POTTERY_ID, "Pottery"), (_BRONZE_WORKING_ID, "Bronze Working")));

        Assert.That(composed.Single().Message, Is.EqualTo("New Technologies are available for research: Bronze Working, Pottery"));
    }

    [Test, Description("A discovery reads with its own frame, so the Player can tell what they finished from what that opened up.")]
    public void ShouldUseTheDiscoveredFrameWhenTypeIsDiscovered()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = PlayerNotificationComposer.Compose(
            [Row(PlayerNotificationType.TechnologyDiscovered, _POTTERY_ID)],
            Names((_POTTERY_ID, "Pottery")));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(composed.Single().Message, Is.EqualTo("Technology discovered: Pottery"));
            Assert.That(composed.Single().Category, Is.EqualTo(InformationCategory.Technology));
        }
    }

    [Test, Description("Names are ordered by display name, so one Round's line reads the same however the rows came back.")]
    public void ShouldOrderNamesByDisplayNameWhenFolding()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = PlayerNotificationComposer.Compose(
            [Row(PlayerNotificationType.TechnologyDiscovered, _BRONZE_WORKING_ID), Row(PlayerNotificationType.TechnologyDiscovered, _POTTERY_ID)],
            Names((_POTTERY_ID, "Pottery"), (_BRONZE_WORKING_ID, "Bronze Working")));

        Assert.That(composed.Single().Message, Is.EqualTo("Technologies discovered: Bronze Working, Pottery"));
    }

    [Test, Description("Discovered comes before available, since the second is usually a consequence of the first and reads that way.")]
    public void ShouldOrderDiscoveredBeforeAvailableWhenBothPresent()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = PlayerNotificationComposer.Compose(
            [Row(PlayerNotificationType.TechnologiesAvailable, _BRONZE_WORKING_ID), Row(PlayerNotificationType.TechnologyDiscovered, _POTTERY_ID)],
            Names((_POTTERY_ID, "Pottery"), (_BRONZE_WORKING_ID, "Bronze Working")));

        Assert.That(
            composed.Select(notification => notification.NotificationType),
            Is.EqualTo([PlayerNotificationType.TechnologyDiscovered, PlayerNotificationType.TechnologiesAvailable]));
    }

    [Test, Description("A row whose type has no frame is skipped rather than throwing, so one withdrawn enum member cannot take the whole panel down.")]
    public void ShouldSkipRowWhenTypeHasNoMeta()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = PlayerNotificationComposer.Compose(
            [Row((PlayerNotificationType)9999, _BRONZE_WORKING_ID), Row(PlayerNotificationType.TechnologyDiscovered, _POTTERY_ID)],
            Names((_POTTERY_ID, "Pottery"), (_BRONZE_WORKING_ID, "Bronze Working")));

        Assert.That(composed.Single().Message, Is.EqualTo("Technology discovered: Pottery"));
    }

    [Test, Description("A subject that resolves to no name is dropped from the line, because naming it '(unknown)' is noise rather than information.")]
    public void ShouldDropNameWhenSubjectDoesNotResolve()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = PlayerNotificationComposer.Compose(
            [Row(PlayerNotificationType.TechnologiesAvailable, _POTTERY_ID), Row(PlayerNotificationType.TechnologiesAvailable, _BRONZE_WORKING_ID)],
            Names((_POTTERY_ID, "Pottery")));

        Assert.That(composed.Single().Message, Is.EqualTo("New Technology is available for research: Pottery"));
    }

    [Test, Description("A notification left with no names at all is dropped, so no frame ever has to render an empty list.")]
    public void ShouldDropNotificationWhenNoNamesResolve()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = PlayerNotificationComposer.Compose(
            [Row(PlayerNotificationType.TechnologiesAvailable, _POTTERY_ID)],
            Names());

        Assert.That(composed, Is.Empty);
    }

    [Test, Description("A row with no subject at all is dropped, since every type in the catalogue so far names something.")]
    public void ShouldDropNotificationWhenRowHasNoSubject()
    {
        var subjectless = new PlayerNotification
        {
            GameId = 1,
            PlayerId = 1,
            RoundNumber = _ROUND_NUMBER,
            NotificationType = PlayerNotificationType.TechnologiesAvailable
        };

        Assert.That(PlayerNotificationComposer.Compose([subjectless], Names()), Is.Empty);
    }

    [Test, Description("A first contact line names the faction and carries the Player behind it, which is what lets the client open their introduction when it is clicked.")]
    public void ShouldCarryThePlayerAFirstContactNotificationIsAbout()
    {
        const int otherPlayerId = 42;

        var row = new PlayerNotification
        {
            GameId = 1,
            PlayerId = 1,
            RoundNumber = _ROUND_NUMBER,
            NotificationType = PlayerNotificationType.FirstContact,
            SubjectType = PlayerNotificationSubjectType.Player,
            SubjectId = otherPlayerId
        };

        var names = new Dictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string> { [(PlayerNotificationSubjectType.Player, otherPlayerId)] = "The Ember Pact" };

        ComposedPlayerNotification composed = PlayerNotificationComposer.Compose([row], names).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(composed.Message, Is.EqualTo("First contact: The Ember Pact have introduced themselves. (+9 Diplomacy experience points)"));
            Assert.That(composed.Category, Is.EqualTo(InformationCategory.Diplomacy));
            Assert.That(composed.SubjectPlayerId, Is.EqualTo(otherPlayerId));
        }
    }

    [Test, Description("An id from any other catalogue is never passed off as a Player's, or clicking a technology would open a stranger's introduction.")]
    public void ShouldCarryNoPlayerWhenTheSubjectIsNotAPlayer()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = PlayerNotificationComposer.Compose(
            [Row(PlayerNotificationType.TechnologyDiscovered, _POTTERY_ID)],
            Names((_POTTERY_ID, "Pottery")));

        Assert.That(composed.Single().SubjectPlayerId, Is.Null);
    }

    [Test, Description("Finds of one type share a line that names each Settlement once and then the open tiles, and leads to the first place named.")]
    public void ShouldGroupFindsByType()
    {
        IReadOnlyList<ComposedPlayerNotification> composed = ComposeFinds(
            (1, new FindPlace(new Coord(1, 1), null)),
            (1, new FindPlace(new Coord(7, 7), "Ur")),
            (2, new FindPlace(new Coord(9, 9), null)),
            (1, new FindPlace(new Coord(8, 8), "Ur")),
            (1, new FindPlace(new Coord(2, 2), null)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(composed.Select(line => line.Message), Is.EqualTo(new[] { "Type 1 found near Ur and at (1, 1), (2, 2)", "Type 2 found at (9, 9)" }));
            Assert.That(composed.Select(line => line.Location), Is.EqualTo(new[] { new Coord(7, 7), new Coord(9, 9) }));
        }
    }

    [TestCase(3, "Type 1 found at (1, 0), (2, 0), (3, 0)", Description = "No count when every tile is listed.")]
    [TestCase(5, "Type 1 found at (1, 0), (2, 0), (3, 0) and 2 more", Description = "The tiles past the third are only counted.")]
    public void ShouldListOnlyTheFirstOpenTiles(int tileCount, string expectedMessage)
    {
        IReadOnlyList<ComposedPlayerNotification> composed = ComposeFinds([.. Enumerable.Range(1, tileCount).Select(x => (1, new FindPlace(new Coord(x, 0), null)))]);

        Assert.That(composed.Single().Message, Is.EqualTo(expectedMessage));
    }

    /// <summary>
    /// Composes one row per find, each on a tile of its own, with every type named after its id.
    /// </summary>
    private static IReadOnlyList<ComposedPlayerNotification> ComposeFinds(params (int TypeId, FindPlace Place)[] finds)
    {
        PlayerNotification[] rows = [.. finds.Select((find, index) => new PlayerNotification
        {
            GameId = 1,
            PlayerId = 1,
            RoundNumber = _ROUND_NUMBER,
            NotificationType = PlayerNotificationType.MapResourceFound,
            SubjectType = PlayerNotificationSubjectType.MapResourceType,
            SubjectId = find.TypeId,
            CampaignMapTileId = index
        })];

        return PlayerNotificationComposer.Compose(
            rows,
            finds.Select(find => find.TypeId).Distinct().ToDictionary(typeId => (PlayerNotificationSubjectType.MapResourceType, typeId), typeId => $"Type {typeId}"),
            finds.Select((find, index) => (find.Place, index)).ToDictionary(pair => pair.index, pair => pair.Place));
    }

    private static PlayerNotification Row(PlayerNotificationType notificationType, int technologyId)
    {
        return new PlayerNotification
        {
            GameId = 1,
            PlayerId = 1,
            RoundNumber = _ROUND_NUMBER,
            NotificationType = notificationType,
            SubjectType = PlayerNotificationSubjectType.Technology,
            SubjectId = technologyId
        };
    }

    private static Dictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string> Names(params (int TechnologyId, string DisplayName)[] names)
    {
        return names.ToDictionary(name => (PlayerNotificationSubjectType.Technology, name.TechnologyId), name => name.DisplayName);
    }
}
