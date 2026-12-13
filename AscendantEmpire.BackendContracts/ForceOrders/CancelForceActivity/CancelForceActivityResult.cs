namespace AscendantEmpire.BackendContracts.ForceOrders.CancelForceActivity;

/// <summary>
/// What cancelling a Force's activity left it with, as the handler returns it.
/// </summary>
public record CancelForceActivityResult
{
    public required int UnitInstanceId { get; init; }
    public required decimal CampaignMovementRemaining { get; init; }
    public required string Message { get; init; }
}
