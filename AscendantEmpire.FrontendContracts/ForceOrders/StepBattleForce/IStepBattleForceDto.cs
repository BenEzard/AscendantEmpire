using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.ForceOrders.StepBattleForce;

/// <summary>
/// The body of a single-tile step on the battle map: which Force moves, and which way.
/// </summary>
/// <remarks>
/// The game and player come from the caller's game token.
/// </remarks>
public interface IStepBattleForceDto
{
    /// <summary>The battle id of anything in the group, as the player's battle map gives it. This is not a Unit id. The whole group moves with it.</summary>
    int BattleUnitId { get; }

    /// <summary>Which of the eight neighbouring tiles to step onto. Serialised as the enum member's name, e.g. <c>NorthEast</c>.</summary>
    MoveDirection Direction { get; }
}
