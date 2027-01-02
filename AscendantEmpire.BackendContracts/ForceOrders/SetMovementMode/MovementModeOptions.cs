using AscendantEmpire.FrontendContracts.ForceOrders.SetMovementMode;

namespace AscendantEmpire.BackendContracts.ForceOrders.SetMovementMode;

/// <inheritdoc cref="IMovementModeOptions"/>
public record MovementModeOptions : IMovementModeOptions
{
    public required string? StealthRefusal { get; init; }

    public required bool IsStealthDelayed { get; init; }
}
