namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// The battle map of one campaign tile, as far as the Player knows it.
/// </summary>
public interface IPlayerBattleMapView
{
    /// <summary>The width and height of the map in tiles.</summary>
    int Size { get; }

    /// <summary>Every tile, row by row from the north-west corner.</summary>
    IReadOnlyCollection<IPlayerBattleMapTile> Tiles { get; }

    /// <summary>What each of the Player's Commands and lone Units can see now.</summary>
    IReadOnlyCollection<IBattleMapObserver> Observers { get; }

    /// <summary>All the Player's own Units on the map.</summary>
    IReadOnlyCollection<IOwnBattleMapUnit> Units { get; }
}
