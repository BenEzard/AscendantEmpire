namespace AscendantEmpire.Domain.Enums.Turns;

/// <summary>
/// What an end-of-Turn possible action asks of the Player, which decides where the client lists it.
/// </summary>
/// <remarks>
/// Finer than <see cref="InformationCategory"/>: one Force can raise two actions of the same category for different reasons, such as needing orders and being in peril.
/// </remarks>
public enum PossibleActionType
{
    /// <summary>
    /// A Force still has movement to spend.
    /// </summary>
    ForceNeedsOrders = 1,

    /// <summary>
    /// A Force will be wiped out at the end of this Turn unless the Player does something about it.
    /// </summary>
    ForceInPeril = 2,

    /// <summary>
    /// Research could be done, but no project is chosen.
    /// </summary>
    ResearchSelection = 3,

    /// <summary>
    /// A trade deal expires unless renewed.
    /// </summary>
    TradeExpiry = 4,

    /// <summary>
    /// A Battle has Units that still have movement to spend.
    /// </summary>
    BattleNeedsOrders = 5,

    /// <summary>
    /// A Force already has orders or is recovering its movement. Asks nothing of the Player, so it never holds up the end of the Turn.
    /// </summary>
    ForceHasOrders = 6
}
