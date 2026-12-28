namespace AscendantEmpire.FrontendContracts.ForceOrders.SplitForce;

/// <summary>
/// The body of an order to divide a Command, or a lone commissioned Unit, into groups for the Battle it is in.
/// </summary>
/// <remarks>
/// The game and player come from the caller's game token. Troops and wounded are not sent, because the server shares them out.
/// </remarks>
public interface ISetBattleGroupsDto
{
    /// <summary>Together they hold everything of the Force still waiting to be deployed, and a single group puts it back together.</summary>
    IReadOnlyCollection<IBattleGroup> Groups { get; }
}

/// <summary>
/// One group of a Force, deployed separately from the rest.
/// </summary>
public interface IBattleGroup
{
    /// <summary>What the group is made of. Pieces of one Unit in the same group become one.</summary>
    IReadOnlyCollection<IBattleGroupPiece> Pieces { get; }
}

/// <summary>
/// A Unit, or a part cut from one for the Battle.
/// </summary>
public interface IBattleGroupPiece
{
    /// <summary>The Unit the piece comes from.</summary>
    int UnitInstanceId { get; }

    /// <summary>The piece's share of the Unit's initial strength.</summary>
    int Size { get; }
}
