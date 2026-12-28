namespace AscendantEmpire.Domain.Enums.Battle;

/// <summary>
/// The part of a battle map a Force starts in: one of its edges, or the middle third.
/// </summary>
/// <remarks>
/// <b>Persisted</b> on <c>UnitInstance</c>, so a member may be renamed but never renumbered. North is the top of the map.
/// </remarks>
public enum BattleDeploymentArea
{
    North = 1,
    East = 2,
    South = 3,
    West = 4,
    Centre = 5
}
