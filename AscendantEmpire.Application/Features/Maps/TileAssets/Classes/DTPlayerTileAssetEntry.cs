using AscendantEmpire.FrontendContracts.TileAssets.GetPlayerTileAssets;

namespace AscendantEmpire.Application.Features.Maps.TileAssets.Classes;

public class DTPlayerTileAssetEntry : IPlayerTileAssetEntry
{
    public int X { get; set; }

    public int Y { get; set; }

    public int AssetId { get; set; }

    public int Quantity { get; set; }

    public bool IsObserved { get; set; }
}
