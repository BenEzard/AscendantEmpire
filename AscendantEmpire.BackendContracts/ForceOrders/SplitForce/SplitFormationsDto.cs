using AscendantEmpire.FrontendContracts.ForceOrders.SplitForce;

namespace AscendantEmpire.BackendContracts.ForceOrders.SplitForce;

/// <inheritdoc cref="ISplitFormationsDto"/>
public record class SplitFormationsDto : ISplitFormationsDto
{
    public IReadOnlyCollection<int> UnitInstanceIds { get; init; } = [];

    /// <inheritdoc cref="ISplitFormationsDto.Groups"/>
    public IReadOnlyCollection<SplitFormationsGroup> Groups { get; init; } = [];

    IReadOnlyCollection<ISplitFormationsGroup> ISplitFormationsDto.Groups => Groups;
}

/// <inheritdoc cref="ISplitFormationsGroup"/>
public record class SplitFormationsGroup : ISplitFormationsGroup
{
    /// <inheritdoc cref="ISplitFormationsGroup.Pieces"/>
    public IReadOnlyCollection<SplitFormationsPiece> Pieces { get; init; } = [];

    IReadOnlyCollection<ISplitFormationsPiece> ISplitFormationsGroup.Pieces => Pieces;
}

/// <inheritdoc cref="ISplitFormationsPiece"/>
public record class SplitFormationsPiece : ISplitFormationsPiece
{
    public int UnitInstanceId { get; init; }

    public int Size { get; init; }

    public bool KeepsOriginal { get; init; }
}
