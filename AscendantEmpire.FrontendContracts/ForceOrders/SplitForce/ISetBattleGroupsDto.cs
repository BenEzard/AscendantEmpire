namespace AscendantEmpire.FrontendContracts.ForceOrders.SplitForce;

/// <summary>
/// The body of an order to divide a Command into groups for the Battle it is in.
/// </summary>
/// <remarks>
/// The game and player come from the caller's game token.
/// </remarks>
public interface ISetBattleGroupsDto
{
    /// <summary>The Unit ids of each group. Together they are every Unit of the Command still waiting to be deployed, and a single group puts it back together.</summary>
    IReadOnlyCollection<IReadOnlyCollection<int>> Groups { get; }
}
