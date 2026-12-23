using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.MapGallery.GetBattleMapPreview;

public interface IBattleMapPreviewTile
{
    int X { get; }
    int Y { get; }

    /// <summary>How high the tile stands: negative is water, zero and up is land.</summary>
    int AltitudeLevel { get; }

    BiomeType BiomeTypeId { get; }

    /// <summary>The detailed ground cover: a sub-biome, a ford, or the plain row of <see cref="BiomeTypeId"/>.</summary>
    BattleMapBiomeType BattleMapBiomeTypeId { get; }
}
