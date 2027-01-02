using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.FrontendContracts.ForceOrders.SetBattleMovementMode;

/// <summary>
/// The body of an order to change how one group travels on the battle map.
/// </summary>
public interface ISetBattleMovementModeDto
{
    /// <summary>The battle id of anything in the group, as the player's battle map gives it. This is not a Unit id. The whole group changes with it.</summary>
    int BattleUnitId { get; }

    MovementMode MovementMode { get; }
}
