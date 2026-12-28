using AscendantEmpire.FrontendContracts.ForceOrders.DeployForce;

namespace AscendantEmpire.BackendContracts.ForceOrders.DeployForce;

/// <inheritdoc cref="IDeployForceDto"/>
public record class DeployForceDto : IDeployForceDto
{
    /// <inheritdoc cref="IDeployForceDto.BattleUnitIds"/>
    public IReadOnlyCollection<int> BattleUnitIds { get; init; } = [];

    /// <inheritdoc cref="IDeployForceDto.X"/>
    public int X { get; init; }

    /// <inheritdoc cref="IDeployForceDto.Y"/>
    public int Y { get; init; }
}
