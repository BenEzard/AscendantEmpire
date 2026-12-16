namespace AscendantEmpire.FrontendContracts.TileAssets.GetPlayerTileAssets;

/// <summary>
/// What a pile's Asset is called and what to draw for it.
/// </summary>
public interface IPlayerTileAssetDescription
{
    int Id { get; }

    string DisplayName { get; }

    /// <summary>
    /// The Asset's own icon, not any MapResource's tile artwork.
    /// </summary>
    string IconPath { get; }
}
