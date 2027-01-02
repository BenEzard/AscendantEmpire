using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.FrontendContracts.ForceOrders.SetMovementMode;

using System.Text.Json.Serialization;

namespace AscendantEmpire.BackendContracts.ForceOrders.SetMovementMode;

public record class SetMovementModeDto : ISetMovementModeDto
{
    public IReadOnlyCollection<int> UnitInstanceIds { get; init; } = [];

    /// <remarks>Required, so a body that leaves it out is refused rather than read as Normal.</remarks>
    [JsonRequired]
    public MovementMode MovementMode { get; init; }
}
