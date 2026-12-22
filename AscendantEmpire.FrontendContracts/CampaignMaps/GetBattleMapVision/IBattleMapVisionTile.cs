using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetBattleMapVision;

public interface IBattleMapVisionTile
{
    int X { get; }
    int Y { get; }
    BiomeType BiomeTypeId { get; }

    /// <summary>How high the tile stands: negative is water, zero and up is land.</summary>
    int AltitudeLevel { get; }

    bool HasTree { get; }
    bool IsWatched { get; }
}
