using AscendantEmpire.FrontendContracts.ForceOrders.SplitForce;

namespace AscendantEmpire.BackendContracts.ForceOrders.SplitForce;

/// <inheritdoc cref="ISetBattleGroupsDto"/>
public record class SetBattleGroupsDto : ISetBattleGroupsDto
{
    /// <inheritdoc cref="ISetBattleGroupsDto.Groups"/>
    public IReadOnlyCollection<BattleGroup> Groups { get; init; } = [];

    IReadOnlyCollection<IBattleGroup> ISetBattleGroupsDto.Groups => Groups;
}

/// <inheritdoc cref="IBattleGroup"/>
public record class BattleGroup : IBattleGroup
{
    /// <inheritdoc cref="IBattleGroup.Pieces"/>
    public IReadOnlyCollection<BattleGroupPiece> Pieces { get; init; } = [];

    IReadOnlyCollection<IBattleGroupPiece> IBattleGroup.Pieces => Pieces;
}

/// <inheritdoc cref="IBattleGroupPiece"/>
public record class BattleGroupPiece : IBattleGroupPiece
{
    public int UnitInstanceId { get; init; }

    public int Size { get; init; }
}
