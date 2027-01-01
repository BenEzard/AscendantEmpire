namespace AscendantEmpire.BackendContracts.Settlements.CreateCommand;

/// <summary>
/// The Command a Settlement has just recruited.
/// </summary>
public record CreateCommandResult
{
    /// <summary>What its owner sees it called, such as "Spearman Command" or "Settler".</summary>
    public required string ForceName { get; init; }
}
