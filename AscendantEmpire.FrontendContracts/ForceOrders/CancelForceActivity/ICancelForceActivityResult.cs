namespace AscendantEmpire.FrontendContracts.ForceOrders.CancelForceActivity;

/// <summary>
/// What cancelling a Force's activity left it with.
/// </summary>
/// <remarks>
/// No map payload: cancelling can take a Structure and its sight off the map, so the client refetches its view.
/// </remarks>
public interface ICancelForceActivityResult
{
    int UnitInstanceId { get; }

    /// <summary>The movement points the Force can still spend this Turn.</summary>
    decimal CampaignMovementRemaining { get; }

    /// <summary>What happened, written to be shown to the player as it stands.</summary>
    string Message { get; }
}
