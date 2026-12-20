using AscendantEmpire.FrontendContracts.ForceOrders.MakeContact;

namespace AscendantEmpire.BackendContracts.ForceOrders.MakeContact;

public record class MakeContactDto : IMakeContactDto
{
    public IReadOnlyCollection<int> UnitInstanceIds { get; init; } = [];
    public bool OnlyOnSharedTile { get; init; }
}
