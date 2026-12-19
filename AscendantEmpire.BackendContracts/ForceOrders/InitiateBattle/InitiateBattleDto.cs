using AscendantEmpire.FrontendContracts.ForceOrders.InitiateBattle;

namespace AscendantEmpire.BackendContracts.ForceOrders.InitiateBattle;

public record class InitiateBattleDto : IInitiateBattleDto
{
    public IReadOnlyCollection<int> UnitInstanceIds { get; init; } = [];
}
