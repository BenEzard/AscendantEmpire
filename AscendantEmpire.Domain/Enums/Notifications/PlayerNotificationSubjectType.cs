namespace AscendantEmpire.Domain.Enums.Notifications;

/// <summary>
/// Which catalogue a <c>PlayerNotification.SubjectId</c> points at.
/// </summary>
/// <remarks>
/// A subject is stored as a type and an id rather than as a name, so the name a notification reads with is whatever its catalogue says at the moment it is read.
/// Numbered from 1, and persisted, so a member may be renamed but never renumbered.
/// </remarks>
public enum PlayerNotificationSubjectType
{
    /// <summary>
    /// A row of the technology catalogue.
    /// </summary>
    Technology = 1,

    /// <summary>
    /// A Settlement, named as its founder called it.
    /// </summary>
    Settlement = 2,

    /// <summary>
    /// A row of the unit component catalogue.
    /// </summary>
    UnitComponent = 3,

    /// <summary>
    /// A unit template.
    /// </summary>
    UnitTemplate = 4,

    /// <summary>
    /// Another Player in the Game, named by their faction.
    /// </summary>
    Player = 5,

    /// <summary>
    /// A MapResourceType.
    /// </summary>
    MapResourceType = 6
}
