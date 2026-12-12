using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;
using AscendantEmpire.FrontendContracts.Technologies.GetTechnologies;

namespace AscendantEmpire.Application.Features.Technologies.Classes;

public class DTCatalogueRequirement : ICatalogueRequirement
{
    public required TechnologyRequirementKind Kind { get; set; }

    public required int RequiredCount { get; set; }

    public BiomeType? BiomeTypeId { get; set; }

    public CampaignMapGeographyType? CampaignMapGeographyTypeId { get; set; }
}
