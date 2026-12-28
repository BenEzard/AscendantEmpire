namespace AscendantEmpire.FrontendContracts.ForceOrders.DeployForce;

/// <summary>
/// The body of an order to put a Command, one of its groups or a lone Unit onto the battle map.
/// </summary>
/// <remarks>
/// The game and player come from the caller's game token.
/// </remarks>
public interface IDeployForceDto
{
    /// <summary>The battle ids of everything waiting in the group, as the player's battle map gives them. These are not Unit ids.</summary>
    IReadOnlyCollection<int> BattleUnitIds { get; }

    /// <summary>The column of the battle map tile, from 0.</summary>
    int X { get; }

    /// <summary>The row of the battle map tile, from 0 at the north.</summary>
    int Y { get; }
}
