using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.Application.Features.Notifications.Classes;

/// <summary>
/// Everything the read side knows about one kind of notification: where it is grouped, where it sorts, whether it folds, and the sentence it reads as.
/// </summary>
/// <remarks>
/// <para>
/// Held in code rather than in the database. The frame pairs with a known set of subjects, which makes it logic, and nothing stores a composed sentence — a row
/// carries one subject while a message may cover several, so the sentence does not exist at the moment a row is written.
/// </para>
/// <para>
/// A type absent from <see cref="ByType"/> is skipped by the composer rather than throwing, so a row left behind by a withdrawn member cannot take a whole
/// digest down with it.
/// </para>
/// </remarks>
/// <param name="Category">The group the notification appears under, which the client reads to place it.</param>
/// <param name="DisplayOrder">Where the notification sorts within a Round's digest. Lower comes first.</param>
/// <param name="Folds">
/// Whether several rows of this type read better as one comma-separated sentence.
/// <para>
/// <b>Not folding is the default.</b> Separate reasons disqualify a type, and they are not the same test. A type that carries a tile cannot fold this way: a
/// folded message covers rows that may hold different tiles, so it would have no single place to pan to. And a type whose instances are about different things
/// should not fold even though it could — two Settlements each finishing a building are two pieces of news, and one line loses which did what.
/// </para>
/// </param>
/// <param name="SingularFrame">The sentence for one name, with <c>{0}</c> where the name goes.</param>
/// <param name="PluralFrame">The sentence for more than one name, with <c>{0}</c> where the comma-separated list goes.</param>
internal sealed record PlayerNotificationTypeMeta(
    InformationCategory Category,
    int DisplayOrder,
    bool Folds,
    string SingularFrame,
    string PluralFrame)
{
    private const string _GOLDEN_AGE_FRAME =
        "A golden age has begun: word of '{0}' is spreading, and newcomers are on their way while it is well fed. More children will be born in all your settlements.";

    private const string _FIND_FRAME = "{0} found {1}";

    // Declared ahead of ByType, which reads it: static fields are set in the order they are written.
    private static readonly string _FIRST_CONTACT_FRAME = $"First contact: {{0}} have introduced themselves. (+{FirstContactRewards.OtherPoints} Diplomacy experience points)";

    /// <summary>
    /// Every kind of notification the read side can compose.
    /// </summary>
    /// <remarks>
    /// Discovered sorts before available because the second is usually a consequence of the first, and reads that way: the Player finished something, and that
    /// opened these up.
    /// </remarks>
    public static readonly IReadOnlyDictionary<PlayerNotificationType, PlayerNotificationTypeMeta> ByType =
        new Dictionary<PlayerNotificationType, PlayerNotificationTypeMeta>
        {
            [PlayerNotificationType.TechnologyDiscovered] = new(
                InformationCategory.Technology,
                DisplayOrder: 10,
                Folds: true,
                SingularFrame: "Technology discovered: {0}",
                PluralFrame: "Technologies discovered: {0}"),

            [PlayerNotificationType.TechnologiesAvailable] = new(
                InformationCategory.Technology,
                DisplayOrder: 20,
                Folds: true,
                SingularFrame: "New Technology is available for research: {0}",
                PluralFrame: "New Technologies are available for research: {0}"),

            // Not folding: each abandoned site is its own piece of news.
            [PlayerNotificationType.SettlementConstructionAbandoned] = new(
                InformationCategory.DomesticManagement,
                DisplayOrder: 30,
                Folds: false,
                SingularFrame: "The founding of settlement '{0}' has been abandoned.",
                PluralFrame: "The founding of settlement '{0}' has been abandoned."),

            [PlayerNotificationType.UnitComponentUnlocked] = new(
                InformationCategory.Military,
                DisplayOrder: 40,
                Folds: true,
                SingularFrame: "New unit component unlocked: {0}",
                PluralFrame: "New unit components unlocked: {0}"),

            [PlayerNotificationType.UnitTemplateUnlocked] = new(
                InformationCategory.Military,
                DisplayOrder: 50,
                Folds: true,
                SingularFrame: "New unit template unlocked: {0}",
                PluralFrame: "New unit templates unlocked: {0}"),

            // Not folding: each line opens its own introduction.
            [PlayerNotificationType.FirstContact] = new(
                InformationCategory.Diplomacy,
                DisplayOrder: 60,
                Folds: false,
                SingularFrame: _FIRST_CONTACT_FRAME,
                PluralFrame: _FIRST_CONTACT_FRAME),

            // Not folding: a Player has only one.
            [PlayerNotificationType.GoldenAgeBegun] = new(
                InformationCategory.DomesticManagement,
                DisplayOrder: 25,
                Folds: false,
                SingularFrame: _GOLDEN_AGE_FRAME,
                PluralFrame: _GOLDEN_AGE_FRAME),

            // Not folding: the composer gives each MapResourceType its own line, where {1} is the places it was found.
            [PlayerNotificationType.MapResourceFound] = new(
                InformationCategory.DomesticManagement,
                DisplayOrder: 27,
                Folds: false,
                SingularFrame: _FIND_FRAME,
                PluralFrame: _FIND_FRAME),
        };
}
