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
    /// <inheritdoc cref="IBattleSplitPart.BattleUnitIds"/>
    public IReadOnlyCollection<int> BattleUnitIds { get; init; } = [];

    /// <inheritdoc cref="IBattleSplitPart.Direction"/>
    public MoveDirection? Direction { get; init; }
}
