namespace AscendantEmpire.FrontendContracts.ForceOrders.SplitForce;

/// <summary>
/// The body of an order to split a Command, or a commissioned Unit, into several Forces.
/// </summary>
/// <remarks>
/// The game and player come from the caller's game token. Troops and wounded are not sent, because the server shares them out.
/// </remarks>
public interface ISplitFormationsDto
{
    /// <summary>Every Unit of the Force being split.</summary>
    IReadOnlyCollection<int> UnitInstanceIds { get; }

    /// <summary>The Forces to split it into. The first with two or more Units keeps the original Command.</summary>
    IReadOnlyCollection<ISplitFormationsGroup> Groups { get; }
}

/// <summary>
/// One of the Forces a split should produce.
/// </summary>
public interface ISplitFormationsGroup
{
    /// <summary>What the Force is made of. Pieces of an unled Unit in the same group become one Unit, and a piece beside the part that keeps its original Unit rejoins it.</summary>
    IReadOnlyCollection<ISplitFormationsPiece> Pieces { get; }
}

/// <summary>
/// A Unit, or a part cut from one.
/// </summary>
public interface ISplitFormationsPiece
{
    /// <summary>The Unit the piece comes from.</summary>
    int UnitInstanceId { get; }

    /// <summary>The piece's full size: a share of a commissioned Unit's initial strength, or of the troops an unled Unit has left.</summary>
    int Size { get; }

    /// <summary>Whether this is the part the existing Unit becomes. Exactly one piece of each Unit is.</summary>
    bool KeepsOriginal { get; }
}
