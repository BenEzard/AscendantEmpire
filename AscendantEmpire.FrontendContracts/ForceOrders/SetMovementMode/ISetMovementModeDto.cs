using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.FrontendContracts.ForceOrders.SetMovementMode;

/// <summary>
/// The body of an order to change how the given Forces travel on the campaign map.
/// </summary>
public interface ISetMovementModeDto
{
    /// <summary>
    /// The Forces to change. Naming any Unit of a Command changes the whole Command.
    /// </summary>
    IReadOnlyCollection<int> UnitInstanceIds { get; }

    MovementMode MovementMode { get; }
}
