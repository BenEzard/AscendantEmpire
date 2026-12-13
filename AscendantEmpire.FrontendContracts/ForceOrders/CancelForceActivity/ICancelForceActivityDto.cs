namespace AscendantEmpire.FrontendContracts.ForceOrders.CancelForceActivity;

/// <summary>
/// The body of an order to cancel whatever a Force is engaged in.
/// </summary>
/// <remarks>
/// The activity is not named: the server knows what the Force is doing. The game and player come from the caller's game token.
/// </remarks>
public interface ICancelForceActivityDto
{
    /// <summary>
    /// Which Force. A <c>UnitInstance</c> id today; see <c>docs/Terminology.md</c>.
    /// </summary>
    int UnitInstanceId { get; }
}
