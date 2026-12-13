using AscendantEmpire.FrontendContracts.ForceOrders.CancelForceActivity;

namespace AscendantEmpire.Application.Features.ForceOrders.Classes;

/// <inheritdoc cref="ICancelForceActivityResult"/>
public class DTCancelForceActivityResult : ICancelForceActivityResult
{
    public int UnitInstanceId { get; set; }
    public decimal CampaignMovementRemaining { get; set; }
    public required string Message { get; set; }
}
