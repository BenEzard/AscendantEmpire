using AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Classes;

public class DTPlayerMapResourceType : IPlayerMapResourceType
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? IconPath { get; set; }

    public string? RequiredTechnologyName { get; set; }
}
