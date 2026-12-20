namespace AscendantEmpire.BackendContracts.ForceOrders.MakeContact;

/// <summary>
/// Who a Player was introduced to, as the handler returns it.
/// </summary>
public record MakeContactResult
{
    public required IReadOnlyCollection<int> IntroducedPlayerIds { get; init; }
}
