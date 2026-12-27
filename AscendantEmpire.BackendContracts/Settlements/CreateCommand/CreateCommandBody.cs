using AscendantEmpire.BackendContracts.Settlements.CreateUnit;

namespace AscendantEmpire.BackendContracts.Settlements.CreateCommand;

/// <summary>
/// The Command a Player wants to recruit in one of their Settlements.
/// </summary>
public record CreateCommandBody
{
    /// <summary>The Units to recruit into it. The same template may appear more than once.</summary>
    public IReadOnlyCollection<CreateUnitBody> Units { get; init; } = [];
}
