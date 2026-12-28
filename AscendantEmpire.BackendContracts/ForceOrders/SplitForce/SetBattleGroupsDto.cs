using AscendantEmpire.FrontendContracts.ForceOrders.SplitForce;

namespace AscendantEmpire.BackendContracts.ForceOrders.SplitForce;

/// <inheritdoc cref="ISetBattleGroupsDto"/>
public record class SetBattleGroupsDto : ISetBattleGroupsDto
{
    public IReadOnlyCollection<IReadOnlyCollection<int>> Groups { get; init; } = [];
}
