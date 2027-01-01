namespace AscendantEmpire.Domain.Enums.Notifications;

/// <summary>
/// What a <c>PlayerNotification</c> row is about — the piece of news it carries.
/// </summary>
/// <remarks>
/// <para>
/// The key a later per-Player opt-out points at, which is why the values are persisted: a member may be renamed but never renumbered. Numbered from 1, so a
/// value nobody set reads as no notification at all.
/// </para>
/// <para>
/// One member per sentence, unlike <c>PlayerReportType</c>. A report is a structured record the client phrases, while a notification's whole text is composed
/// server-side from the frame its type owns, so two phrasings are two members rather than two renderings of one record.
/// </para>
/// </remarks>
public enum PlayerNotificationType
{
    /// <summary>
    /// Technologies whose prerequisites and requirements the Player has now satisfied, so each can be taken on as a project.
    /// </summary>
    TechnologiesAvailable = 1,

    /// <summary>
    /// Technologies the Player finished researching.
    /// </summary>
    TechnologyDiscovered = 2,

    /// <summary>
    /// A Settlement's builder had too few hands left to finish it in reasonable time, so it abandoned the work and is gone.
    /// </summary>
    SettlementConstructionAbandoned = 3,

    /// <summary>
    /// Unit components a discovered Technology made available to the Player's designs.
    /// </summary>
    UnitComponentUnlocked = 4,

    /// <summary>
    /// Global unit templates whose body and fitted components the Player has now all unlocked.
    /// </summary>
    UnitTemplateUnlocked = 5,

    /// <summary>
    /// Another Player introduced themselves.
    /// </summary>
    FirstContact = 6,

    /// <summary>
    /// The Player completed their first village, which started their golden age.
    /// </summary>
    GoldenAgeBegun = 7,

    /// <summary>
    /// The Player found a MapResource of a type, on the row's tile.
    /// </summary>
    MapResourceFound = 8
}
