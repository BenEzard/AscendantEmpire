namespace AscendantEmpire.BackendContracts.Settlements.CreateCommand;

/// <summary>
/// One Unit of a Command a Player wants to recruit.
/// </summary>
public record CreateCommandUnit
{
    public int UnitTemplateId { get; init; }

    public int Troops { get; init; }
}
