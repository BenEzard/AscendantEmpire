namespace AscendantEmpire.Domain.Enums.Battle;

/// <summary>
/// An action the Player can take with a selected Force on a battle map.
/// </summary>
/// <remarks>
/// Kept apart from <c>ForceActionType</c>, whose actions belong to the campaign map. The values double as the toolbar's display order.
/// </remarks>
public enum BattleActionType
{
    None = 0,

    /// <summary>
    /// Divide a deployed Command, or one of its groups, onto the tiles around it.
    /// </summary>
    SplitForce = 1000
}
