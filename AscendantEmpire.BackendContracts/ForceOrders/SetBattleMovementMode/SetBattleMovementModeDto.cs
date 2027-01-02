using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.FrontendContracts.ForceOrders.SetBattleMovementMode;

using System.Text.Json.Serialization;

namespace AscendantEmpire.BackendContracts.ForceOrders.SetBattleMovementMode;

/// <inheritdoc cref="ISetBattleMovementModeDto"/>
public record class SetBattleMovementModeDto : ISetBattleMovementModeDto
{
    /// <inheritdoc cref="ISetBattleMovementModeDto.BattleUnitId"/>
    public int BattleUnitId { get; init; }

    /// <remarks>Required, so a body that leaves it out is refused rather than read as Normal.</remarks>
    [JsonRequired]
    public MovementMode MovementMode { get; init; }
}
