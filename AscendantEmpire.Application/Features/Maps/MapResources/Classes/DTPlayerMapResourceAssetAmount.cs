using AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Classes;

public class DTPlayerMapResourceAssetAmount : IPlayerMapResourceAssetAmount
{
    public int AssetId { get; set; }

    public decimal EstimatedAmount { get; set; }
}
