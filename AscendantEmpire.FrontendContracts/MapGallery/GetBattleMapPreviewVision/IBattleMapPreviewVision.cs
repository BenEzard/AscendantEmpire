using AscendantEmpire.FrontendContracts.Maps;

namespace AscendantEmpire.FrontendContracts.MapGallery.GetBattleMapPreviewVision;

/// <summary>
/// What a Unit of a given Sight would see from one tile of a previewed Battle Map.
/// </summary>
public interface IBattleMapPreviewVision
{
    /// <summary>The tiles where it would see an enemy, row by row from the north-west corner. The one looked from is always among them.</summary>
    IReadOnlyCollection<ICoord> SeenTiles { get; }
}
