namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// The battle map of one campaign tile, as far as the Player knows it.
/// </summary>
public interface IPlayerBattleMapView
{
    /// <summary>The Battle the Player is fighting here now, which the battle turn routes take; null when there is none.</summary>
    int? BattleId { get; }

    /// <summary>The width and height of the map in tiles.</summary>
    int Size { get; }

    /// <summary>Every tile, row by row from the north-west corner.</summary>
    IReadOnlyCollection<IPlayerBattleMapTile> Tiles { get; }

    /// <summary>What each of the Player's Commands and lone Units can see now.</summary>
    IReadOnlyCollection<IBattleMapObserver> Observers { get; }

    /// <summary>All the Player's own Units on the map.</summary>
    IReadOnlyCollection<IOwnBattleMapUnit> Units { get; }

    /// <summary>Where each of the Player's groups on the map could step. Enemies' are never sent.</summary>
    IReadOnlyCollection<IBattleMapGroupSteps> GroupSteps { get; }

    /// <summary>The Player's own Units waiting to be put on the map. Enemies' are never sent.</summary>
    IReadOnlyCollection<IUndeployedUnit> UndeployedUnits { get; }
}
