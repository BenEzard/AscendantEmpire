namespace AscendantEmpire.FrontendContracts.ForceOrders.InitiateBattle;

/// <summary>
/// The body of an order to attack the enemies sharing the given Forces' tile.
/// </summary>
/// <remarks>
/// Neither the tile nor the enemies are named: the server knows where the Forces stand and who else is there. The game and player come from the caller's game token.
/// </remarks>
public interface IInitiateBattleDto
{
    /// <summary>
    /// The Forces that attack, all on one tile. <c>UnitInstance</c> ids today; see <c>docs/Terminology.md</c>.
    /// </summary>
    IReadOnlyCollection<int> UnitInstanceIds { get; }
}
