using AscendantEmpire.FrontendContracts.ForceOrders.MakeContact;

namespace AscendantEmpire.Application.Features.ForceOrders.Classes;

/// <inheritdoc cref="IMakeContactResult"/>
public class DTMakeContactResult : IMakeContactResult
{
    public IReadOnlyCollection<int> IntroducedPlayerIds { get; set; } = [];
}
