namespace AscendantEmpire.FrontendContracts.ForceOrders.MakeContact;

/// <summary>
/// Who the caller was introduced to.
/// </summary>
public interface IMakeContactResult
{
    /// <summary>The players met by this order, whose details the players list now includes.</summary>
    IReadOnlyCollection<int> IntroducedPlayerIds { get; }
}
