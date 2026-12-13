using AscendantEmpire.FrontendContracts.ForceOrders.CancelForceActivity;

namespace AscendantEmpire.BackendContracts.ForceOrders.CancelForceActivity;

public record class CancelForceActivityDto : ICancelForceActivityDto
{
    public int UnitInstanceId { get; init; }
}
