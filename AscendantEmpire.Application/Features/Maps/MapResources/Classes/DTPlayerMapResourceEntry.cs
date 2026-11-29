using AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Classes;

public class DTPlayerMapResourceEntry : IPlayerMapResourceEntry
{
    public int X { get; set; }

    public int Y { get; set; }

    public byte Slot { get; set; }

    public int MapResourceTypeId { get; set; }

    public bool IsObserved { get; set; }

    public decimal? EstimatedQuantity { get; set; }

    public IReadOnlyCollection<IPlayerMapResourceAssetAmount> AssetAmounts { get; set; } = [];
}
