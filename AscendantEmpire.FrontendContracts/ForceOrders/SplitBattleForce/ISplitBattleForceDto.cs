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
    /// <summary>What is in the part.</summary>
    IReadOnlyCollection<IBattleSplitPiece> Pieces { get; }

    /// <summary>The neighbouring tile it goes to. Null for the one part that stays.</summary>
    MoveDirection? Direction { get; }
}

/// <summary>
/// A Unit in one part of a split Force, or the formations cut from it for that part.
/// </summary>
public interface IBattleSplitPiece
{
    /// <summary>The battle id of what it is cut from, as the player's battle map gives it. This is not a Unit id.</summary>
    int BattleUnitId { get; }

    /// <summary>How much of its size is in the part. Together the pieces with one id have all of it.</summary>
    int Size { get; }
}
