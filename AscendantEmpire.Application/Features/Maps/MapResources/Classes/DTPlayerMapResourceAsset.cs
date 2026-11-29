using AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Classes;

public class DTPlayerMapResourceAsset : IPlayerMapResourceAsset
{
    public int Id { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string IconPath { get; set; } = string.Empty;
}
