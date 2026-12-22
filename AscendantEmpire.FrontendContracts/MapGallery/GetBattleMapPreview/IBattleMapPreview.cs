namespace AscendantEmpire.FrontendContracts.MapGallery.GetBattleMapPreview;

/// <summary>
/// The Battle Map a campaign tile would have in a game with a given seed and size.
/// </summary>
public interface IBattleMapPreview
{
    /// <summary>The width and height of the map in tiles.</summary>
    int Size { get; }

    /// <summary>The seed asked for, as text because a JavaScript number cannot hold every seed exactly.</summary>
    string Seed { get; }

    /// <summary>Every tile, row by row from the north-west corner.</summary>
    IReadOnlyCollection<IBattleMapPreviewTile> Tiles { get; }
}
