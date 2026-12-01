namespace AscendantEmpire.FrontendContracts.Assets.GetPlayerAssets;

/// <summary>
/// One meta-category the Player has unlocked, and the categories visible beneath it.
/// </summary>
/// <remarks>
/// <see cref="Categories"/> always holds at least one category: a meta-category with nothing available under it is left out of the tree entirely.
/// </remarks>
public interface IPlayerAssetMetaCategory
{
    int Id { get; }

    /// <summary>
    /// The meta-category's unique code, e.g. "ConstructionMaterials".
    /// </summary>
    string Code { get; }

    string DisplayName { get; }

    /// <summary>
    /// Root-relative URL of the icon shown for this meta-category in the Assets toolbar group.
    /// </summary>
    string IconPath { get; }

    int SortOrder { get; }

    IReadOnlyCollection<IPlayerAssetCategory> Categories { get; }
}
