using AscendantEmpire.FrontendContracts.TileAssets.GetPlayerTileAssets;

namespace AscendantEmpire.Application.Features.Maps.TileAssets.Classes;

public class DTPlayerTileAssetDescription : IPlayerTileAssetDescription
{
    public int Id { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string IconPath { get; set; } = string.Empty;
}
