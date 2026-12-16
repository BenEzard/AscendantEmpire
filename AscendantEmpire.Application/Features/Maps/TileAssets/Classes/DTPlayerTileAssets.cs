using AscendantEmpire.FrontendContracts.TileAssets.GetPlayerTileAssets;

namespace AscendantEmpire.Application.Features.Maps.TileAssets.Classes;

public class DTPlayerTileAssets : IPlayerTileAssets
{
    public IReadOnlyCollection<IPlayerTileAssetEntry> Piles { get; set; } = [];

    public IReadOnlyCollection<IPlayerTileAssetDescription> Assets { get; set; } = [];
}
