using AscendantEmpire.Domain.Enums;
using AscendantEmpire.FrontendContracts.Maps;

namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One of the Player's lone Units, or one group of a Command, with what it alone can see.
/// </summary>
/// <remarks>
/// Kept apart because Forces do not share what they watch on a battle map: an enemy seen by one is not shown while another is selected.
/// </remarks>
public interface IBattleMapObserver
{
    /// <summary>Unit or Command.</summary>
    RecordType RecordType { get; }

    int Id { get; }

    /// <summary>Which group of a divided Command this is. Null for a lone Unit, and for the Units left with the rest of the Command.</summary>
    int? BattleGroupNumber { get; }

    IReadOnlyCollection<ICoord> WatchedTiles { get; }

    /// <summary>Other Players' Units on the watched tiles.</summary>
    IReadOnlyCollection<IBattleMapUnit> Enemies { get; }
}
