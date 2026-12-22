namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetBattleMapVision;

/// <summary>
/// A whole battle map, marked with what a Unit of a given Sight would see from one of its tiles. For the developer tool only.
/// </summary>
public interface IBattleMapVision
{
    /// <summary>The width and height of the map in tiles.</summary>
    int Size { get; }

    /// <summary>How many tiles away the Unit would see, before anything blocks its view.</summary>
    int Range { get; }

    /// <summary>Every tile, row by row from the north-west corner.</summary>
    IReadOnlyCollection<IBattleMapVisionTile> Tiles { get; }
}
