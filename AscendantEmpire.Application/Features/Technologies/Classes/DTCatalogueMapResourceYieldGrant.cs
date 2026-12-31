using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.Technologies.GetTechnologies;

namespace AscendantEmpire.Application.Features.Technologies.Classes;

public class DTCatalogueMapResourceYieldGrant : ICatalogueMapResourceYieldGrant
{
    public required int MapResourceTypeId { get; set; }

    public required string MapResourceTypeDisplayName { get; set; }

    public BiomeType? BiomeTypeId { get; set; }

    public CampaignMapGeographyType? CampaignMapGeographyTypeId { get; set; }

    public required int MaximumBonus { get; set; }
}
