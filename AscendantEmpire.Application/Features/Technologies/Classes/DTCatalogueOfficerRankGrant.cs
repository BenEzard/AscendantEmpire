using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.Technologies.GetTechnologies;

namespace AscendantEmpire.Application.Features.Technologies.Classes;

public class DTCatalogueOfficerRankGrant : ICatalogueOfficerRankGrant
{
    public required DomainType MovementDomain { get; set; }

    public required int Level { get; set; }
}
