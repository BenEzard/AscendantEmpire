namespace AscendantEmpire.BackendContracts.Settlements.CreateUnit;

/// <summary>
/// The Unit a Player wants to recruit in one of their Settlements.
/// </summary>
public record CreateUnitBody
{
    public int UnitTemplateId { get; init; }

    public int Troops { get; init; }
}
