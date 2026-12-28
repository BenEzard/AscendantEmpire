using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.ForceOrders.StepBattleForce;

namespace AscendantEmpire.BackendContracts.ForceOrders.StepBattleForce;

/// <inheritdoc cref="IStepBattleForceDto"/>
public record class StepBattleForceDto : IStepBattleForceDto
{
    /// <inheritdoc cref="IStepBattleForceDto.BattleUnitId"/>
    public int BattleUnitId { get; init; }

    /// <inheritdoc cref="IStepBattleForceDto.Direction"/>
    public MoveDirection Direction { get; init; }
}
