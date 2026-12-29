namespace AscendantEmpire.Domain.Enums.Games;

/// <summary>
/// Something a Player can achieve once in a Game.
/// </summary>
/// <remarks>
/// Persisted, so a member may be renamed but never renumbered.
/// </remarks>
public enum PlayerMilestoneType
{
    /// <summary>
    /// The Player completed their first village. Camps do not count.
    /// </summary>
    FirstVillageCompleted = 1
}
