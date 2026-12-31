using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.ForceOrders.SplitBattleForce;

namespace AscendantEmpire.BackendContracts.ForceOrders.SplitBattleForce;

/// <inheritdoc cref="ISplitBattleForceDto"/>
public record class SplitBattleForceDto : ISplitBattleForceDto
{
    /// <inheritdoc cref="ISplitBattleForceDto.Parts"/>
    public IReadOnlyCollection<BattleSplitPart> Parts { get; init; } = [];

    IReadOnlyCollection<IBattleSplitPart> ISplitBattleForceDto.Parts => Parts;
}

/// <inheritdoc cref="IBattleSplitPart"/>
public record class BattleSplitPart : IBattleSplitPart
{
    /// <inheritdoc cref="IBattleSplitPart.Pieces"/>
    public IReadOnlyCollection<BattleSplitPiece> Pieces { get; init; } = [];

    /// <inheritdoc cref="IBattleSplitPart.Direction"/>
    public MoveDirection? Direction { get; init; }

    IReadOnlyCollection<IBattleSplitPiece> IBattleSplitPart.Pieces => Pieces;
}

/// <inheritdoc cref="IBattleSplitPiece"/>
public record class BattleSplitPiece : IBattleSplitPiece
{
    /// <inheritdoc cref="IBattleSplitPiece.BattleUnitId"/>
    public int BattleUnitId { get; init; }

    /// <inheritdoc cref="IBattleSplitPiece.Size"/>
    public int Size { get; init; }
}
