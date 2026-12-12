using AscendantEmpire.FrontendContracts.Technologies.GetPlayerResearch;

namespace AscendantEmpire.Application.Features.Technologies.Classes;

public class DTDiscoveredTechnology : IDiscoveredTechnology
{
    public required int TechnologyId { get; set; }

    public required string DisplayName { get; set; }

    public required int DiscoveredOnRound { get; set; }
}
