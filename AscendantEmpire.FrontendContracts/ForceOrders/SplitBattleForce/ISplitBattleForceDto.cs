using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.ForceOrders.SplitBattleForce;

/// <summary>
/// The body of an order to split a deployed Force onto the tiles around it.
/// </summary>
/// <remarks>
/// The game and player come from the caller's game token.
/// </remarks>
public interface ISplitBattleForceDto
{
    /// <summary>Together they hold the whole Force.</summary>
    IReadOnlyCollection<IBattleSplitPart> Parts { get; }
}

/// <summary>
/// One part of a split Force, on a tile of its own.
/// </summary>
public interface IBattleSplitPart
{
    /// <summary>The battle ids of what is in the part, as the player's battle map gives them. These are not Unit ids.</summary>
    IReadOnlyCollection<int> BattleUnitIds { get; }

    /// <summary>The neighbouring tile it goes to. Null for the one part that stays.</summary>
    MoveDirection? Direction { get; }
}
