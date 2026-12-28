using AscendantEmpire.Domain.Enums;
using AscendantEmpire.FrontendContracts.Maps;

namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One of the Player's Commands or lone Units, with what it can see. The groups it is divided into share this view.
/// </summary>
/// <remarks>
/// Kept apart because separate Forces do not share what they watch on a battle map: an enemy seen by one is not shown while another is selected.
/// </remarks>
public interface IBattleMapObserver
{
    /// <summary>Unit or Command.</summary>
    RecordType RecordType { get; }

    /// <summary>The Command's id, or the lone Unit's own id.</summary>
    int Id { get; }

    IReadOnlyCollection<ICoord> WatchedTiles { get; }

    /// <summary>Other Players' Units on the watched tiles.</summary>
    IReadOnlyCollection<IBattleMapUnit> Enemies { get; }
}
