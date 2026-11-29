namespace AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// One Asset a Distribution holds, described once for every amount that names it.
/// </summary>
public interface IPlayerMapResourceAsset
{
    int Id { get; }

    /// <summary>
    /// What the Player calls the Asset, e.g. "Oak".
    /// </summary>
    string DisplayName { get; }

    /// <summary>
    /// The Asset's catalogue image, as a root-relative URL.
    /// </summary>
    /// <remarks>
    /// Never null, unlike a MapResourceType's: an Asset whose path is empty falls back to a generic glyph where it is drawn rather than being left off the
    /// tile.
    /// </remarks>
    string IconPath { get; }
}
